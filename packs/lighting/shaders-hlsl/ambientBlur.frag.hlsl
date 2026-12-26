struct SurfaceSample
{
    float3 lot;
    float z;
    float soft;
    int cls;
};

static const int2 _1698[8] = { int2(-1, 1), int2(4, 1), int2(1, -1), int2(1, 4), int2(-1, 2), int2(4, 2), int2(2, -1), int2(2, 4) };
static const int2 _2172[8] = { int2(2, 0), int2(-2, 0), int2(0, 2), int2(0, -2), int2(2, 2), int2(-2, 2), int2(2, -2), int2(-2, -2) };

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

Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);
Texture2D<float4> liftMap : register(t3, space2);
SamplerState _liftMap_sampler : register(s3, space2);
Texture2D<float4> groundMap : register(t2, space2);
SamplerState _groundMap_sampler : register(s2, space2);
Texture2D<float4> simMaskMap : register(t4, space2);
SamplerState _simMaskMap_sampler : register(s4, space2);
Texture2D<float4> ambientMap : register(t0, space2);
SamplerState _ambientMap_sampler : register(s0, space2);
Texture2D<float4> previousLightMap : register(t5, space2);
SamplerState _previousLightMap_sampler : register(s5, space2);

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

float3 lotPoint(float2 scene, float key, bool terrain, float2 frame)
{
    float2 local = scene - frame;
    float _73;
    if (terrain)
    {
        _73 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _73 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _73;
    float _97;
    if (terrain)
    {
        _97 = key;
    }
    else
    {
        _97 = key - (0.800000011920928955078125f * h);
    }
    float s = _97;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

SurfaceSample surfaceSampleAt(int2 pixel, bool hasLift, bool hasSimMask)
{
    SurfaceSample s;
    s.lot = 0.0f.xxx;
    s.z = -100000.0f;
    s.soft = 0.0f;
    s.cls = -1;
    float depth = depthMap.Load(int3(pixel, 0)).x;
    bool terrain = depth >= 1.0f;
    float scale = max(ambient_view.z, 0.25f);
    float4 _191;
    if (hasLift)
    {
        _191 = liftMap.Load(int3(pixel, 0));
    }
    else
    {
        _191 = 0.0f.xxxx;
    }
    float4 lift = _191;
    bool _208;
    if (terrain)
    {
        _208 = lift.z <= 0.5f;
    }
    else
    {
        _208 = terrain;
    }
    if (_208)
    {
        int2 lim = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
        int s1 = max(1, int(round(scale * 0.550000011920928955078125f)));
        int s2 = max(2, int(round(scale * 1.14999997615814208984375f)));
        float dL = min(depthMap.Load(int3(clamp(pixel - int2(s1, 0), int2(0, 0), lim), 0)).x, depthMap.Load(int3(clamp(pixel - int2(s2, 0), int2(0, 0), lim), 0)).x);
        if (dL < 1.0f)
        {
            float dR = min(depthMap.Load(int3(clamp(pixel + int2(s1, 0), int2(0, 0), lim), 0)).x, depthMap.Load(int3(clamp(pixel + int2(s2, 0), int2(0, 0), lim), 0)).x);
            float dU = min(depthMap.Load(int3(clamp(pixel - int2(0, s1), int2(0, 0), lim), 0)).x, depthMap.Load(int3(clamp(pixel - int2(0, s2), int2(0, 0), lim), 0)).x);
            float dD = min(depthMap.Load(int3(clamp(pixel + int2(0, s1), int2(0, 0), lim), 0)).x, depthMap.Load(int3(clamp(pixel + int2(0, s2), int2(0, 0), lim), 0)).x);
            bool _331 = max(dR, max(dU, dD)) < 1.0f;
            bool _340;
            if (_331)
            {
                _340 = abs(dL - dR) < 0.00179999996908009052276611328125f;
            }
            else
            {
                _340 = _331;
            }
            bool _348;
            if (_340)
            {
                _348 = abs(dU - dD) < 0.00179999996908009052276611328125f;
            }
            else
            {
                _348 = _340;
            }
            if (_348)
            {
                depth = 0.25f * (((dL + dR) + dU) + dD);
                terrain = false;
            }
        }
    }
    if (terrain)
    {
        depth = groundMap.Load(int3(pixel, 0)).x;
    }
    if (depth >= 1.0f)
    {
        return s;
    }
    float2 scene = ((float2(pixel) + 0.5f.xx) - ambient_view.xy) / scale.xx;
    float _394;
    if (terrain)
    {
        _394 = ambient_view.w;
    }
    else
    {
        _394 = 0.0f;
    }
    float key = ((0.62000000476837158203125f - depth) / 0.0030000000260770320892333984375f) + _394;
    float2 param = scene;
    float param_1 = key;
    bool param_2 = terrain;
    float2 param_3 = ambient_frame.xy;
    float3 surface = lotPoint(param, param_1, param_2, param_3);
    int cls = int(terrain);
    if (hasLift)
    {
        if (lift.z > 0.5f)
        {
            surface += (float3(1.25f, 1.25f, 1.0f) * lift.y);
            key = (surface.x + surface.y) + (0.800000011920928955078125f * surface.z);
            cls = 2;
        }
        else
        {
            bool _445 = !terrain;
            bool _452;
            if (_445)
            {
                _452 = lift.z < (-0.00200000009499490261077880859375f);
            }
            else
            {
                _452 = _445;
            }
            if (_452)
            {
                s.soft = clamp(-lift.z, 0.0f, 1.0f);
            }
        }
    }
    else
    {
        if (terrain)
        {
            key = (surface.x + surface.y) + (0.800000011920928955078125f * surface.z);
        }
    }
    if ((cls == 0) && hasSimMask)
    {
        s.soft = max(s.soft, simMaskMap.Load(int3(pixel, 0)).x * 0.64999997615814208984375f);
    }
    s.lot = surface;
    s.z = key * 27.7128124237060546875f;
    s.cls = cls;
    return s;
}

bool reconstructPlane(SurfaceSample c, SurfaceSample l, SurfaceSample r, SurfaceSample u, SurfaceSample d, float scale, float pStep, out float3 outN)
{
    outN = float3(0.0f, 0.0f, 1.0f);
    float maxStep = ((0.300000011920928955078125f * pStep) / max(scale, 0.3499999940395355224609375f)) + 0.119999997317790985107421875f;
    bool _518 = l.cls == c.cls;
    bool _529;
    if (_518)
    {
        _529 = length(c.lot - l.lot) < maxStep;
    }
    else
    {
        _529 = _518;
    }
    bool lOk = _529;
    bool _535 = r.cls == c.cls;
    bool _546;
    if (_535)
    {
        _546 = length(r.lot - c.lot) < maxStep;
    }
    else
    {
        _546 = _535;
    }
    bool rOk = _546;
    bool _552 = u.cls == c.cls;
    bool _563;
    if (_552)
    {
        _563 = length(c.lot - u.lot) < maxStep;
    }
    else
    {
        _563 = _552;
    }
    bool uOk = _563;
    bool _569 = d.cls == c.cls;
    bool _580;
    if (_569)
    {
        _580 = length(d.lot - c.lot) < maxStep;
    }
    else
    {
        _580 = _569;
    }
    bool dOk = _580;
    if (!(((lOk && rOk) && uOk) && dOk))
    {
        return false;
    }
    float curvX = length((r.lot - c.lot) - (c.lot - l.lot));
    float curvY = length((d.lot - c.lot) - (c.lot - u.lot));
    if (max(curvX, curvY) > (0.07500000298023223876953125f * max(1.0f, pStep / max(scale, 1.0f))))
    {
        return false;
    }
    float3 cr = cross(r.lot - l.lot, d.lot - u.lot);
    float crLen = length(cr);
    if (crLen <= 9.9999999747524270787835121154785e-07f)
    {
        return false;
    }
    outN = cr / crLen.xxx;
    return true;
}

float effectiveDepthDelta(SurfaceSample here, SurfaceSample tap, bool isPlanar, float3 nLot, float2 deltaPx, float scale, float localTol)
{
    float rawDz = abs(tap.z - here.z);
    float minSoft = min(here.soft, tap.soft);
    bool _681;
    if (isPlanar)
    {
        _681 = tap.cls == here.cls;
    }
    else
    {
        _681 = isPlanar;
    }
    if (_681)
    {
        float planeDist = abs(dot(nLot, tap.lot - here.lot));
        float maxInPlane = (length(deltaPx) / (13.5f * max(scale, 0.25f))) + 0.119999997317790985107421875f;
        float excess3D = max(0.0f, length(tap.lot - here.lot) - maxInPlane);
        return ((planeDist * 2.150000095367431640625f) + (excess3D * 1.85000002384185791015625f)) * 27.7128124237060546875f;
    }
    bool _724 = here.cls >= 1;
    bool _730;
    if (_724)
    {
        _730 = tap.cls >= 1;
    }
    else
    {
        _730 = _724;
    }
    bool snowVsTerrain = _730;
    float _740;
    if ((tap.cls != here.cls) && (!snowVsTerrain))
    {
        _740 = (1.5499999523162841796875f * localTol) * (1.0f - smoothstep(0.100000001490116119384765625f, 0.550000011920928955078125f, minSoft));
    }
    else
    {
        _740 = 0.0f;
    }
    float clsPenalty = _740;
    bool _758 = min(here.cls, tap.cls) == 0;
    bool _767;
    if (_758)
    {
        _767 = max(here.cls, tap.cls) == 2;
    }
    else
    {
        _767 = _758;
    }
    if (_767)
    {
        clsPenalty = 8.0f * localTol;
    }
    return rawDz + clsPenalty;
}

float4 resolveLight(int2 pixel)
{
    int2 limit = int2(ambient_extent.xy) - int2(1, 1);
    if (any(bool2(pixel.x > limit.x, pixel.y > limit.y)))
    {
        return float4(0.5f, 0.5f, 0.5f, -1.0f);
    }
    uint _798_dummy_parameter;
    bool hasLift = int2(spvTextureSize(liftMap, uint(0), _798_dummy_parameter)).x > 1;
    uint _804_dummy_parameter;
    bool hasSimMask = int2(spvTextureSize(simMaskMap, uint(0), _804_dummy_parameter)).x > 1;
    float scale = max(ambient_view.z, 0.25f);
    float tolerance = lerp(3.2000000476837158203125f, 8.5f, clamp((1.5f - ambient_view.z) / 1.0f, 0.0f, 1.0f));
    float _825;
    if (ambient_extent.w > 0.5f)
    {
        _825 = ambient_extent.w;
    }
    else
    {
        _825 = 1.0f;
    }
    float ambScale = _825;
    float3 total = 0.0f.xxx;
    float weight = 0.0f;
    if (ambScale > 1.5f)
    {
        uint _842_dummy_parameter;
        int2 ambLimit = int2(spvTextureSize(ambientMap, uint(0), _842_dummy_parameter)) - int2(1, 1);
        float2 pCenter = float2(pixel) + 0.5f.xx;
        float param = ambScale;
        float2 ambCoord = ((pCenter - 0.5f.xx) - termShift(param)) / ambScale.xx;
        int2 baseAmb = int2(floor(ambCoord)) - int2(1, 1);
        float rMax = 1.96000003814697265625f * ambScale;
        float3 minC = 2.0f.xxx;
        float3 maxC = (-1.0f).xxx;
        float3 c00 = 0.5f.xxx;
        float3 c10 = 0.5f.xxx;
        float3 c01 = 0.5f.xxx;
        float3 c11 = 0.5f.xxx;
        float3 radTotal = 0.0f.xxx;
        float radWeight = 0.0f;
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                int2 ambTap = clamp(baseAmb + int2(x, y), int2(0, 0), ambLimit);
                float3 v = ambientMap.Load(int3(ambTap, 0)).xyz;
                minC = min(minC, v);
                maxC = max(maxC, v);
                if ((y == 1) && (x == 1))
                {
                    c00 = v;
                }
                else
                {
                    if ((y == 1) && (x == 2))
                    {
                        c10 = v;
                    }
                    else
                    {
                        if ((y == 2) && (x == 1))
                        {
                            c01 = v;
                        }
                        else
                        {
                            if ((y == 2) && (x == 2))
                            {
                                c11 = v;
                            }
                        }
                    }
                }
                float2 param_1 = float2(ambTap);
                float param_2 = ambScale;
                int2 fullTap = clamp(int2(termPixel(param_1, param_2)), int2(0, 0), limit);
                float uDist = clamp(1.0f - (length((float2(fullTap) + 0.5f.xx) - pCenter) / rMax), 0.0f, 1.0f);
                float sw = (uDist * uDist) * (3.0f - (2.0f * uDist));
                radTotal += (v * sw);
                radWeight += sw;
            }
        }
        float2 biFrac = clamp(ambCoord - float2(baseAmb + int2(1, 1)), 0.0f.xx, 1.0f.xx);
        float3 biCol = lerp(lerp(c00, c10, biFrac.x.xxx), lerp(c01, c11, biFrac.x.xxx), biFrac.y.xxx);
        float3 span = maxC - minC;
        float maxSpan = max(span.x, max(span.y, span.z));
        float dC = depthMap.Load(int3(pixel, 0)).x;
        bool _1054;
        if (hasLift)
        {
            _1054 = liftMap.Load(int3(pixel, 0)).z > 0.5f;
        }
        else
        {
            _1054 = hasLift;
        }
        bool snow = _1054;
        if (maxSpan <= 0.0024999999441206455230712890625f)
        {
            bool _1061 = dC >= 1.0f;
            bool _1070;
            if (_1061)
            {
                _1070 = groundMap.Load(int3(pixel, 0)).x >= 1.0f;
            }
            else
            {
                _1070 = _1061;
            }
            if (_1070)
            {
                return float4(0.5f, 0.5f, 0.5f, -1.0f);
            }
            float _1076;
            if (snow)
            {
                _1076 = 2.0f;
            }
            else
            {
                _1076 = float(dC >= 1.0f);
            }
            return float4(biCol, _1076);
        }
        int2 pTL = clamp(pixel + int2(-3, -3), int2(0, 0), limit);
        int2 pTR = clamp(pixel + int2(3, -3), int2(0, 0), limit);
        int2 pBL = clamp(pixel + int2(-3, 3), int2(0, 0), limit);
        int2 pBR = clamp(pixel + int2(3, 3), int2(0, 0), limit);
        float dTL = depthMap.Load(int3(pTL, 0)).x;
        float dTR = depthMap.Load(int3(pTR, 0)).x;
        float dBL = depthMap.Load(int3(pBL, 0)).x;
        float dBR = depthMap.Load(int3(pBR, 0)).x;
        if (min(dC, min(min(dTL, dTR), min(dBL, dBR))) >= 1.0f)
        {
            float gC = groundMap.Load(int3(pixel, 0)).x;
            if (gC >= 1.0f)
            {
                return float4(0.5f, 0.5f, 0.5f, -1.0f);
            }
            float gTL = groundMap.Load(int3(pTL, 0)).x;
            float gBR = groundMap.Load(int3(pBR, 0)).x;
            if ((max(abs(gTL - gC), abs(gBR - gC)) < 0.00120000005699694156646728515625f) && (radWeight > 9.9999997473787516355514526367188e-05f))
            {
                return float4(radTotal / radWeight.xxx, snow ? 2.0f : 1.0f);
            }
        }
        else
        {
            bool _1204 = maxSpan <= 0.008000000379979610443115234375f;
            bool _1217;
            if (_1204)
            {
                _1217 = max(dC, max(max(dTL, dTR), max(dBL, dBR))) < 1.0f;
            }
            else
            {
                _1217 = _1204;
            }
            bool _1229;
            if (_1217)
            {
                _1229 = abs((0.5f * (dTL + dBR)) - dC) < 0.00011999999696854501962661743164062f;
            }
            else
            {
                _1229 = _1217;
            }
            bool _1240;
            if (_1229)
            {
                _1240 = abs((0.5f * (dTR + dBL)) - dC) < 0.00011999999696854501962661743164062f;
            }
            else
            {
                _1240 = _1229;
            }
            bool _1254;
            if (_1240)
            {
                _1254 = max(abs(dBR - dTL), abs(dBL - dTR)) < 0.00200000009499490261077880859375f;
            }
            else
            {
                _1254 = _1240;
            }
            bool _1270;
            if (_1254)
            {
                bool _1258 = !hasSimMask;
                bool _1269;
                if (!_1258)
                {
                    _1269 = simMaskMap.Load(int3(pixel, 0)).x <= 0.001000000047497451305389404296875f;
                }
                else
                {
                    _1269 = _1258;
                }
                _1270 = _1269;
            }
            else
            {
                _1270 = _1254;
            }
            if (_1270 && (radWeight > 9.9999997473787516355514526367188e-05f))
            {
                if (!hasLift)
                {
                    return float4(radTotal / radWeight.xxx, 0.0f);
                }
                float4 lC = liftMap.Load(int3(pixel, 0));
                float4 lTL = liftMap.Load(int3(pTL, 0));
                float4 lBR = liftMap.Load(int3(pBR, 0));
                bool _1306 = lC.z <= 0.5f;
                bool _1312;
                if (_1306)
                {
                    _1312 = lTL.z <= 0.5f;
                }
                else
                {
                    _1312 = _1306;
                }
                bool _1318;
                if (_1312)
                {
                    _1318 = lBR.z <= 0.5f;
                }
                else
                {
                    _1318 = _1312;
                }
                if (_1318)
                {
                    return float4(radTotal / radWeight.xxx, 0.0f);
                }
                bool _1332 = lC.z > 0.5f;
                bool _1338;
                if (_1332)
                {
                    _1338 = lTL.z > 0.5f;
                }
                else
                {
                    _1338 = _1332;
                }
                bool _1344;
                if (_1338)
                {
                    _1344 = lBR.z > 0.5f;
                }
                else
                {
                    _1344 = _1338;
                }
                bool _1362;
                if (_1344)
                {
                    _1362 = max(abs(lTL.y - lC.y), abs(lBR.y - lC.y)) < 0.0599999986588954925537109375f;
                }
                else
                {
                    _1362 = _1344;
                }
                if (_1362)
                {
                    return float4(radTotal / radWeight.xxx, 2.0f);
                }
            }
        }
        int2 param_3 = pixel;
        bool param_4 = hasLift;
        bool param_5 = hasSimMask;
        SurfaceSample here = surfaceSampleAt(param_3, param_4, param_5);
        if (here.cls < 0)
        {
            return float4(0.5f, 0.5f, 0.5f, -1.0f);
        }
        int _1392;
        if (here.cls == 0)
        {
            _1392 = max(1, int(ceil(scale * 1.14999997615814208984375f)));
        }
        else
        {
            _1392 = 1;
        }
        int pStep = _1392;
        int2 param_6 = clamp(pixel + int2(-pStep, 0), int2(0, 0), limit);
        bool param_7 = hasLift;
        bool param_8 = hasSimMask;
        SurfaceSample sL = surfaceSampleAt(param_6, param_7, param_8);
        int2 param_9 = clamp(pixel + int2(pStep, 0), int2(0, 0), limit);
        bool param_10 = hasLift;
        bool param_11 = hasSimMask;
        SurfaceSample sR = surfaceSampleAt(param_9, param_10, param_11);
        int2 param_12 = clamp(pixel + int2(0, -pStep), int2(0, 0), limit);
        bool param_13 = hasLift;
        bool param_14 = hasSimMask;
        SurfaceSample sU = surfaceSampleAt(param_12, param_13, param_14);
        int2 param_15 = clamp(pixel + int2(0, pStep), int2(0, 0), limit);
        bool param_16 = hasLift;
        bool param_17 = hasSimMask;
        SurfaceSample sD = surfaceSampleAt(param_15, param_16, param_17);
        SurfaceSample param_18 = here;
        SurfaceSample param_19 = sL;
        SurfaceSample param_20 = sR;
        SurfaceSample param_21 = sU;
        SurfaceSample param_22 = sD;
        float param_23 = scale;
        float param_24 = float(pStep);
        float3 param_25;
        bool _1474 = reconstructPlane(param_18, param_19, param_20, param_21, param_22, param_23, param_24, param_25);
        float3 nLot = param_25;
        bool isPlanar = _1474;
        float bestDz = 1000000000.0f;
        float maxTapZ = -1000000000.0f;
        float bestLuma = -1.0f;
        float3 bestColor = 0.5f.xxx;
        float3 brightColor = c00;
        float _1629;
        for (int y_1 = 0; y_1 < 4; y_1++)
        {
            for (int x_1 = 0; x_1 < 4; x_1++)
            {
                int2 ambTap_1 = clamp(baseAmb + int2(x_1, y_1), int2(0, 0), ambLimit);
                float2 param_26 = float2(ambTap_1);
                float param_27 = ambScale;
                int2 fullTap_1 = clamp(int2(termPixel(param_26, param_27)), int2(0, 0), limit);
                float2 fullCenter = float2(fullTap_1) + 0.5f.xx;
                float2 delta = fullCenter - pCenter;
                float uDist_1 = clamp(1.0f - (length(delta) / rMax), 0.0f, 1.0f);
                if (uDist_1 <= 0.0f)
                {
                    continue;
                }
                int2 param_28 = fullTap_1;
                bool param_29 = hasLift;
                bool param_30 = hasSimMask;
                SurfaceSample tap = surfaceSampleAt(param_28, param_29, param_30);
                if (tap.cls < 0)
                {
                    continue;
                }
                float3 tapCol = ambientMap.Load(int3(ambTap_1, 0)).xyz;
                float localTol = tolerance + (22.0f * smoothstep(0.100000001490116119384765625f, 0.64999997615814208984375f, min(here.soft, tap.soft)));
                SurfaceSample param_31 = here;
                SurfaceSample param_32 = tap;
                bool param_33 = isPlanar;
                float3 param_34 = nLot;
                float2 param_35 = delta;
                float param_36 = scale;
                float param_37 = localTol;
                float dz = effectiveDepthDelta(param_31, param_32, param_33, param_34, param_35, param_36, param_37);
                maxTapZ = max(maxTapZ, tap.z);
                float lum = dot(tapCol, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f));
                if (lum > bestLuma)
                {
                    bestLuma = lum;
                    brightColor = tapCol;
                }
                if (dz < bestDz)
                {
                    bestDz = dz;
                    bestColor = tapCol;
                }
                float spatialW = (uDist_1 * uDist_1) * (3.0f - (2.0f * uDist_1));
                bool _1622 = here.cls == 0;
                bool _1628;
                if (_1622)
                {
                    _1628 = tap.cls == 0;
                }
                else
                {
                    _1628 = _1622;
                }
                if (_1628)
                {
                    _1629 = (0.2800000011920928955078125f * smoothstep(0.60000002384185791015625f, 0.89999997615814208984375f, uDist_1)) * (1.0f - smoothstep(5.0f, 18.0f, dz));
                }
                else
                {
                    _1629 = 0.0f;
                }
                float creaseAA = _1629;
                float w = max(exp((-dz) / localTol), creaseAA) * spatialW;
                total += (tapCol * w);
                weight += w;
            }
        }
        if (weight < 0.0500000007450580596923828125f)
        {
            float rOuter = 2.849999904632568359375f * ambScale;
            for (int i = 0; i < 8; i++)
            {
                int2 ambTap_2 = clamp(baseAmb + _1698[i], int2(0, 0), ambLimit);
                float2 param_38 = float2(ambTap_2);
                float param_39 = ambScale;
                int2 fullTap_2 = clamp(int2(termPixel(param_38, param_39)), int2(0, 0), limit);
                float2 fullCenter_1 = float2(fullTap_2) + 0.5f.xx;
                float2 delta_1 = fullCenter_1 - pCenter;
                float uDist_2 = clamp(1.0f - (length(delta_1) / rOuter), 0.0f, 1.0f);
                if (uDist_2 <= 0.0f)
                {
                    continue;
                }
                int2 param_40 = fullTap_2;
                bool param_41 = hasLift;
                bool param_42 = hasSimMask;
                SurfaceSample tap_1 = surfaceSampleAt(param_40, param_41, param_42);
                if (tap_1.cls < 0)
                {
                    continue;
                }
                float localTol_1 = tolerance + (22.0f * smoothstep(0.100000001490116119384765625f, 0.64999997615814208984375f, min(here.soft, tap_1.soft)));
                SurfaceSample param_43 = here;
                SurfaceSample param_44 = tap_1;
                bool param_45 = isPlanar;
                float3 param_46 = nLot;
                float2 param_47 = delta_1;
                float param_48 = scale;
                float param_49 = localTol_1;
                float dz_1 = effectiveDepthDelta(param_43, param_44, param_45, param_46, param_47, param_48, param_49);
                float3 tapCol_1 = ambientMap.Load(int3(ambTap_2, 0)).xyz;
                maxTapZ = max(maxTapZ, tap_1.z);
                if (dz_1 < bestDz)
                {
                    bestDz = dz_1;
                    bestColor = tapCol_1;
                }
                float w_1 = exp((-dz_1) / localTol_1) * ((uDist_2 * uDist_2) * (3.0f - (2.0f * uDist_2)));
                total += (tapCol_1 * w_1);
                weight += w_1;
            }
        }
        bool3 _1831 = ((here.z - maxTapZ) > (2.5f * tolerance)).xxx;
        float3 fallbackCol = float3(_1831.x ? brightColor.x : bestColor.x, _1831.y ? brightColor.y : bestColor.y, _1831.z ? brightColor.z : bestColor.z);
        float3 _1836;
        if (weight > 9.9999997473787516355514526367188e-05f)
        {
            _1836 = total / weight.xxx;
        }
        else
        {
            _1836 = fallbackCol;
        }
        float3 resolved = _1836;
        return float4(resolved, float(here.cls));
    }
    int2 param_50 = pixel;
    bool param_51 = hasLift;
    bool param_52 = hasSimMask;
    SurfaceSample here_1 = surfaceSampleAt(param_50, param_51, param_52);
    if (here_1.cls < 0)
    {
        return float4(0.5f, 0.5f, 0.5f, -1.0f);
    }
    int gIdx = 0;
    SurfaceSample grid[9];
    SurfaceSample _1897;
    for (int y_2 = -1; y_2 <= 1; y_2++)
    {
        for (int x_2 = -1; x_2 <= 1; x_2++)
        {
            int _1890 = gIdx;
            gIdx = _1890 + 1;
            if ((x_2 == 0) && (y_2 == 0))
            {
                _1897 = here_1;
            }
            else
            {
                int2 param_53 = clamp(pixel + int2(x_2, y_2), int2(0, 0), limit);
                bool param_54 = hasLift;
                bool param_55 = hasSimMask;
                _1897 = surfaceSampleAt(param_53, param_54, param_55);
            }
            grid[_1890] = _1897;
        }
    }
    int _1925;
    if (here_1.cls == 0)
    {
        _1925 = max(1, int(ceil(scale * 1.14999997615814208984375f)));
    }
    else
    {
        _1925 = 1;
    }
    int pStep1 = _1925;
    bool _1938;
    float3 nLot_1;
    if (pStep1 == 1)
    {
        SurfaceSample param_56 = here_1;
        SurfaceSample param_57 = grid[3];
        SurfaceSample param_58 = grid[5];
        SurfaceSample param_59 = grid[1];
        SurfaceSample param_60 = grid[7];
        float param_61 = scale;
        float param_62 = 1.0f;
        float3 param_63;
        bool _1962 = reconstructPlane(param_56, param_57, param_58, param_59, param_60, param_61, param_62, param_63);
        nLot_1 = param_63;
        _1938 = _1962;
    }
    else
    {
        int2 param_64 = clamp(pixel + int2(-pStep1, 0), int2(0, 0), limit);
        bool param_65 = hasLift;
        bool param_66 = hasSimMask;
        int2 param_67 = clamp(pixel + int2(pStep1, 0), int2(0, 0), limit);
        bool param_68 = hasLift;
        bool param_69 = hasSimMask;
        int2 param_70 = clamp(pixel + int2(0, -pStep1), int2(0, 0), limit);
        bool param_71 = hasLift;
        bool param_72 = hasSimMask;
        int2 param_73 = clamp(pixel + int2(0, pStep1), int2(0, 0), limit);
        bool param_74 = hasLift;
        bool param_75 = hasSimMask;
        SurfaceSample param_76 = here_1;
        SurfaceSample param_77 = surfaceSampleAt(param_64, param_65, param_66);
        SurfaceSample param_78 = surfaceSampleAt(param_67, param_68, param_69);
        SurfaceSample param_79 = surfaceSampleAt(param_70, param_71, param_72);
        SurfaceSample param_80 = surfaceSampleAt(param_73, param_74, param_75);
        float param_81 = scale;
        float param_82 = float(pStep1);
        float3 param_83;
        bool _2027 = reconstructPlane(param_76, param_77, param_78, param_79, param_80, param_81, param_82, param_83);
        nLot_1 = param_83;
        _1938 = _2027;
    }
    bool isPlanar_1 = _1938;
    float _2034;
    if (here_1.cls == 0)
    {
        _2034 = max(tolerance * 2.099999904632568359375f, 9.5f);
    }
    else
    {
        _2034 = tolerance;
    }
    float baseTol1 = _2034;
    gIdx = 0;
    for (int y_3 = -1; y_3 <= 1; y_3++)
    {
        for (int x_3 = -1; x_3 <= 1; x_3++)
        {
            int2 tapPx = clamp(pixel + int2(x_3, y_3), int2(0, 0), limit);
            int _2070 = gIdx;
            gIdx = _2070 + 1;
            SurfaceSample tap_2 = grid[_2070];
            if (tap_2.cls < 0)
            {
                continue;
            }
            float localTol_2 = baseTol1 + (22.0f * smoothstep(0.100000001490116119384765625f, 0.64999997615814208984375f, min(here_1.soft, tap_2.soft)));
            SurfaceSample param_84 = here_1;
            SurfaceSample param_85 = tap_2;
            bool param_86 = isPlanar_1;
            float3 param_87 = nLot_1;
            float2 param_88 = float2(float(x_3), float(y_3));
            float param_89 = scale;
            float param_90 = localTol_2;
            float dz_2 = effectiveDepthDelta(param_84, param_85, param_86, param_87, param_88, param_89, param_90);
            float w_2 = exp((-dz_2) / localTol_2) * exp((-float((x_3 * x_3) + (y_3 * y_3))) / 2.599999904632568359375f);
            total += (ambientMap.Load(int3(tapPx, 0)).xyz * w_2);
            weight += w_2;
        }
    }
    float outerFade = smoothstep(1.14999997615814208984375f, 1.64999997615814208984375f, ambient_view.z);
    if (outerFade > 0.001000000047497451305389404296875f)
    {
        for (int i_1 = 0; i_1 < 8; i_1++)
        {
            float d2 = float((_2172[i_1].x * _2172[i_1].x) + (_2172[i_1].y * _2172[i_1].y));
            float outerSpatial = outerFade * exp((-d2) / 3.400000095367431640625f);
            int2 tapPx_1 = clamp(pixel + _2172[i_1], int2(0, 0), limit);
            int2 param_91 = tapPx_1;
            bool param_92 = hasLift;
            bool param_93 = hasSimMask;
            SurfaceSample tap_3 = surfaceSampleAt(param_91, param_92, param_93);
            if (tap_3.cls < 0)
            {
                continue;
            }
            float localTol_3 = baseTol1 + (22.0f * smoothstep(0.100000001490116119384765625f, 0.64999997615814208984375f, min(here_1.soft, tap_3.soft)));
            SurfaceSample param_94 = here_1;
            SurfaceSample param_95 = tap_3;
            bool param_96 = isPlanar_1;
            float3 param_97 = nLot_1;
            float2 param_98 = float2(_2172[i_1]);
            float param_99 = scale;
            float param_100 = localTol_3;
            float dz_3 = effectiveDepthDelta(param_94, param_95, param_96, param_97, param_98, param_99, param_100);
            float w_3 = exp((-dz_3) / localTol_3) * outerSpatial;
            total += (ambientMap.Load(int3(tapPx_1, 0)).xyz * w_3);
            weight += w_3;
        }
    }
    float3 _2279;
    if (weight > 9.9999997473787516355514526367188e-05f)
    {
        _2279 = total / weight.xxx;
    }
    else
    {
        _2279 = ambientMap.Load(int3(pixel, 0)).xyz;
    }
    float3 outCol = _2279;
    return float4(outCol, float(here_1.cls));
}

void frag_main()
{
    int2 param = int2(gl_FragCoord.xy);
    color = resolveLight(param);
    bool _2315 = ambient_previousView.z <= 0.0f;
    bool _2323;
    if (!_2315)
    {
        _2323 = color.w < 0.0f;
    }
    else
    {
        _2323 = _2315;
    }
    bool _2330;
    if (!_2323)
    {
        _2330 = color.w > 1.0f;
    }
    else
    {
        _2330 = _2323;
    }
    if (_2330)
    {
        return;
    }
    float2 scene = (gl_FragCoord.xy - ambient_view.xy) / ambient_view.z.xx;
    float2 previousPx = (scene * ambient_previousView.z) + ambient_previousView.xy;
    bool _2357 = any(bool2(previousPx.x < 0.5f.xx.x, previousPx.y < 0.5f.xx.y));
    bool _2369;
    if (!_2357)
    {
        float2 _2366 = ambient_extent.xy - 0.5f.xx;
        _2369 = any(bool2(previousPx.x > _2366.x, previousPx.y > _2366.y));
    }
    else
    {
        _2369 = _2357;
    }
    if (_2369)
    {
        return;
    }
    uint _2375_dummy_parameter;
    bool _2377 = int2(spvTextureSize(simMaskMap, uint(0), _2375_dummy_parameter)).x > 1;
    bool _2388;
    if (_2377)
    {
        _2388 = simMaskMap.Load(int3(int2(gl_FragCoord.xy), 0)).x > 0.0f;
    }
    else
    {
        _2388 = _2377;
    }
    if (_2388)
    {
        return;
    }
    float4 history = previousLightMap.SampleLevel(_previousLightMap_sampler, previousPx / ambient_extent.xy, 0.0f);
    if (abs(history.w - color.w) > 0.100000001490116119384765625f)
    {
        return;
    }
    float3 delta = history.xyz - color.xyz;
    float difference = max(max(abs(delta.x), abs(delta.y)), abs(delta.z));
    float4 _2436 = color;
    float3 _2438 = _2436.xyz + (delta * (0.64999997615814208984375f * (1.0f - smoothstep(0.02500000037252902984619140625f, 0.100000001490116119384765625f, difference))));
    color.x = _2438.x;
    color.y = _2438.y;
    color.z = _2438.z;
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
