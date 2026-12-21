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

Texture2D<float4> origMap : register(t2, space2);
SamplerState _origMap_sampler : register(s2, space2);
Texture2D<float4> stageMap : register(t0, space2);
SamplerState _stageMap_sampler : register(s0, space2);
Texture2D<float4> simMap : register(t3, space2);
SamplerState _simMap_sampler : register(s3, space2);
Texture2D<float4> folActMap : register(t1, space2);
SamplerState _folActMap_sampler : register(s1, space2);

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

float3 unlitOutdoor(float3 c)
{
    return c / max(ambient_outdoorTint.xyz, 0.0199999995529651641845703125f.xxx);
}

float autumnEdgeMetric(float3 c)
{
    float3 param = c;
    float3 p = sqrt(max(unlitOutdoor(param), 0.0f.xxx));
    return dot(p, float3(0.300000011920928955078125f, 0.560000002384185791015625f, 0.14000000059604644775390625f)) + (0.36000001430511474609375f * (p.x - p.z));
}

float3 mixPerceptual(float3 a, float3 b, float t)
{
    float3 m = lerp(sqrt(max(a, 0.0f.xxx)), sqrt(max(b, 0.0f.xxx)), clamp(t, 0.0f, 1.0f).xxx);
    return m * m;
}

void frag_main()
{
    int2 ip = int2(floor(gl_FragCoord.xy));
    float4 origFull = origMap.Load(int3(ip, 0));
    float2 pixel = float2(ip) + 0.5f.xx;
    bool _124 = pixel.x >= ambient_extent.x;
    bool _134;
    if (!_124)
    {
        _134 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _134 = _124;
    }
    if (_134)
    {
        color = origFull;
        return;
    }
    int2 maxI = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    float3 cM = stageMap.Load(int3(ip, 0)).xyz;
    float3 origM = origFull.xyz;
    uint _166_dummy_parameter;
    bool hasSim = int2(spvTextureSize(simMap, uint(0), _166_dummy_parameter)).x > 1;
    bool _178;
    if (hasSim)
    {
        _178 = simMap.Load(int3(ip, 0)).x > 0.5f;
    }
    else
    {
        _178 = hasSim;
    }
    if (_178)
    {
        float3 _184 = abs(cM - origM);
        float4 _190;
        if (all(bool3(_184.x < 9.9999997473787516355514526367188e-05f.xxx.x, _184.y < 9.9999997473787516355514526367188e-05f.xxx.y, _184.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
        {
            _190 = origFull;
        }
        else
        {
            _190 = float4(cM, 1.0f);
        }
        color = _190;
        return;
    }
    float fM = folActMap.Load(int3(ip, 0)).x;
    float fN = folActMap.Load(int3(clamp(ip + int2(0, -1), int2(0, 0), maxI), 0)).x;
    float fS = folActMap.Load(int3(clamp(ip + int2(0, 1), int2(0, 0), maxI), 0)).x;
    float fW = folActMap.Load(int3(clamp(ip + int2(-1, 0), int2(0, 0), maxI), 0)).x;
    float fE = folActMap.Load(int3(clamp(ip + int2(1, 0), int2(0, 0), maxI), 0)).x;
    float fNW = folActMap.Load(int3(clamp(ip + int2(-1, -1), int2(0, 0), maxI), 0)).x;
    float fNE = folActMap.Load(int3(clamp(ip + int2(1, -1), int2(0, 0), maxI), 0)).x;
    float fSW = folActMap.Load(int3(clamp(ip + int2(-1, 1), int2(0, 0), maxI), 0)).x;
    float fSE = folActMap.Load(int3(clamp(ip + int2(1, 1), int2(0, 0), maxI), 0)).x;
    float fMax = max(fM, max(max(max(fN, fS), max(fE, fW)), max(max(fNW, fNE), max(fSW, fSE))));
    if (fMax < 0.02999999932944774627685546875f)
    {
        float3 _316 = abs(cM - origM);
        float4 _319;
        if (all(bool3(_316.x < 9.9999997473787516355514526367188e-05f.xxx.x, _316.y < 9.9999997473787516355514526367188e-05f.xxx.y, _316.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
        {
            _319 = origFull;
        }
        else
        {
            _319 = float4(cM, 1.0f);
        }
        color = _319;
        return;
    }
    float3 cN = stageMap.Load(int3(clamp(ip + int2(0, -1), int2(0, 0), maxI), 0)).xyz;
    float3 cS = stageMap.Load(int3(clamp(ip + int2(0, 1), int2(0, 0), maxI), 0)).xyz;
    float3 cW = stageMap.Load(int3(clamp(ip + int2(-1, 0), int2(0, 0), maxI), 0)).xyz;
    float3 cE = stageMap.Load(int3(clamp(ip + int2(1, 0), int2(0, 0), maxI), 0)).xyz;
    float3 cNW = stageMap.Load(int3(clamp(ip + int2(-1, -1), int2(0, 0), maxI), 0)).xyz;
    float3 cNE = stageMap.Load(int3(clamp(ip + int2(1, -1), int2(0, 0), maxI), 0)).xyz;
    float3 cSW = stageMap.Load(int3(clamp(ip + int2(-1, 1), int2(0, 0), maxI), 0)).xyz;
    float3 cSE = stageMap.Load(int3(clamp(ip + int2(1, 1), int2(0, 0), maxI), 0)).xyz;
    float3 param = cM;
    float lM = autumnEdgeMetric(param);
    float3 param_1 = cN;
    float lN = autumnEdgeMetric(param_1);
    float3 param_2 = cS;
    float lS = autumnEdgeMetric(param_2);
    float3 param_3 = cW;
    float lW = autumnEdgeMetric(param_3);
    float3 param_4 = cE;
    float lE = autumnEdgeMetric(param_4);
    float3 param_5 = cNW;
    float lNW = autumnEdgeMetric(param_5);
    float3 param_6 = cNE;
    float lNE = autumnEdgeMetric(param_6);
    float3 param_7 = cSW;
    float lSW = autumnEdgeMetric(param_7);
    float3 param_8 = cSE;
    float lSE = autumnEdgeMetric(param_8);
    float lMin = min(lM, min(min(lN, lS), min(lE, lW)));
    float lMax = max(lM, max(max(lN, lS), max(lE, lW)));
    float lRange = lMax - lMin;
    if (lRange < max(0.02999999932944774627685546875f, abs(lMax) * 0.054999999701976776123046875f))
    {
        float3 _475 = abs(cM - origM);
        float4 _478;
        if (all(bool3(_475.x < 9.9999997473787516355514526367188e-05f.xxx.x, _475.y < 9.9999997473787516355514526367188e-05f.xxx.y, _475.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
        {
            _478 = origFull;
        }
        else
        {
            _478 = float4(cM, 1.0f);
        }
        color = _478;
        return;
    }
    float edgeHorz = (abs((((-2.0f) * lW) + lNW) + lSW) + (2.0f * abs((((-2.0f) * lM) + lN) + lS))) + abs((((-2.0f) * lE) + lNE) + lSE);
    float edgeVert = (abs((((-2.0f) * lN) + lNW) + lNE) + (2.0f * abs((((-2.0f) * lM) + lW) + lE))) + abs((((-2.0f) * lS) + lSW) + lSE);
    bool isHorz = edgeHorz >= edgeVert;
    float l1 = isHorz ? lN : lW;
    float l2 = isHorz ? lS : lE;
    float g1 = abs(l1 - lM);
    float g2 = abs(l2 - lM);
    bool is1Steeper = g1 >= g2;
    float gradScaled = 0.23999999463558197021484375f * max(g1, g2);
    int2 _578;
    if (isHorz)
    {
        _578 = int2(0, is1Steeper ? (-1) : 1);
    }
    else
    {
        _578 = int2(is1Steeper ? (-1) : 1, 0);
    }
    int2 stepPerp = _578;
    bool2 _592 = isHorz.xx;
    int2 stepTan = int2(_592.x ? int2(1, 0).x : int2(0, 1).x, _592.y ? int2(1, 0).y : int2(0, 1).y);
    float lAvg = 0.5f * (lM + (is1Steeper ? l1 : l2));
    float lEndN = lAvg;
    float lEndP = lAvg;
    bool doneN = false;
    bool doneP = false;
    int distN = 7;
    int distP = 7;
    for (int s = 1; s <= 6; s++)
    {
        if (!doneN)
        {
            int2 pN = clamp(ip - (stepTan * s.xx), int2(0, 0), maxI);
            int2 pNp = clamp(pN + stepPerp, int2(0, 0), maxI);
            float3 param_9 = stageMap.Load(int3(pN, 0)).xyz;
            float3 param_10 = stageMap.Load(int3(pNp, 0)).xyz;
            float aN = 0.5f * (autumnEdgeMetric(param_9) + autumnEdgeMetric(param_10));
            lEndN = aN - lAvg;
            if (abs(lEndN) >= gradScaled)
            {
                doneN = true;
                distN = s;
            }
        }
        if (!doneP)
        {
            int2 pP = clamp(ip + (stepTan * s.xx), int2(0, 0), maxI);
            int2 pPp = clamp(pP + stepPerp, int2(0, 0), maxI);
            float3 param_11 = stageMap.Load(int3(pP, 0)).xyz;
            float3 param_12 = stageMap.Load(int3(pPp, 0)).xyz;
            float aP = 0.5f * (autumnEdgeMetric(param_11) + autumnEdgeMetric(param_12));
            lEndP = aP - lAvg;
            if (abs(lEndP) >= gradScaled)
            {
                doneP = true;
                distP = s;
            }
        }
        if (doneN && doneP)
        {
            break;
        }
    }
    float dMin = float(min(distN, distP));
    float spanLen = float(distN + distP);
    bool goodSpan = (((distN <= distP) ? lEndN : lEndP) < 0.0f) != (lM < lAvg);
    float _747;
    if (goodSpan)
    {
        _747 = max(0.0f, 0.5f - (dMin / spanLen));
    }
    else
    {
        _747 = 0.0f;
    }
    float edgeBlend = _747;
    float avg9 = (((((2.0f * (((lN + lS) + lE) + lW)) + lNW) + lNE) + lSW) + lSE) / 12.0f;
    float subpix = clamp(abs(avg9 - lM) / max(lRange, 9.9999997473787516355514526367188e-05f), 0.0f, 1.0f);
    subpix = smoothstep(0.0f, 1.0f, subpix);
    float subpixAA = (0.579999983310699462890625f * subpix) * subpix;
    int2 perpPx = clamp(ip + stepPerp, int2(0, 0), maxI);
    bool _809;
    if (hasSim)
    {
        _809 = simMap.Load(int3(perpPx, 0)).x > 0.5f;
    }
    else
    {
        _809 = hasSim;
    }
    bool perpSim = _809;
    float _812;
    if (perpSim)
    {
        _812 = 0.0f;
    }
    else
    {
        _812 = max(edgeBlend, subpixAA) * smoothstep(0.02999999932944774627685546875f, 0.1599999964237213134765625f, fMax);
    }
    float finalBlend = _812;
    float3 _828;
    if (stepPerp.y < 0)
    {
        _828 = cN;
    }
    else
    {
        float3 _836;
        if (stepPerp.y > 0)
        {
            _836 = cS;
        }
        else
        {
            bool3 _846 = (stepPerp.x < 0).xxx;
            _836 = float3(_846.x ? cW.x : cE.x, _846.y ? cW.y : cE.y, _846.z ? cW.z : cE.z);
        }
        _828 = _836;
    }
    float3 perpCol = _828;
    float fMinCard = min(fM, min(min(fN, fS), min(fE, fW)));
    float3 cardSqrt = (((sqrt(max(cN, 0.0f.xxx)) + sqrt(max(cS, 0.0f.xxx))) + sqrt(max(cW, 0.0f.xxx))) + sqrt(max(cE, 0.0f.xxx))) * 0.25f;
    float3 _882;
    if (fMinCard > 0.449999988079071044921875f)
    {
        float3 param_13 = cardSqrt * cardSqrt;
        float3 param_14 = perpCol;
        float param_15 = clamp(edgeBlend * 2.0f, 0.0f, 1.0f);
        _882 = mixPerceptual(param_13, param_14, param_15);
    }
    else
    {
        _882 = perpCol;
    }
    float3 targetCol = _882;
    float3 param_16 = cM;
    float3 param_17 = targetCol;
    float param_18 = clamp(finalBlend, 0.0f, 0.680000007152557373046875f);
    float3 aaCol = mixPerceptual(param_16, param_17, param_18);
    float3 _912 = abs(aaCol - origM);
    float4 _915;
    if (all(bool3(_912.x < 9.9999997473787516355514526367188e-05f.xxx.x, _912.y < 9.9999997473787516355514526367188e-05f.xxx.y, _912.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
    {
        _915 = origFull;
    }
    else
    {
        _915 = float4(aaCol, 1.0f);
    }
    color = _915;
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
