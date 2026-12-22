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

Texture2D<float4> origMap : register(t1, space2);
SamplerState _origMap_sampler : register(s1, space2);
Texture2D<float4> resolvedMap : register(t0, space2);
SamplerState _resolvedMap_sampler : register(s0, space2);
Texture2D<float4> simMap : register(t2, space2);
SamplerState _simMap_sampler : register(s2, space2);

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

float snowLuma(float3 c)
{
    float3 param = c;
    return sqrt(max(dot(unlitOutdoor(param), float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)), 0.0f));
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
    bool _113 = pixel.x >= ambient_extent.x;
    bool _123;
    if (!_113)
    {
        _123 = pixel.y >= ambient_extent.y;
    }
    else
    {
        _123 = _113;
    }
    if (_123)
    {
        color = origFull;
        return;
    }
    int2 maxI = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    float4 cM = resolvedMap.Load(int3(ip, 0));
    float3 origM = origFull.xyz;
    uint _154_dummy_parameter;
    bool hasSim = int2(spvTextureSize(simMap, uint(0), _154_dummy_parameter)).x > 1;
    bool _166;
    if (hasSim)
    {
        _166 = simMap.Load(int3(ip, 0)).x > 0.5f;
    }
    else
    {
        _166 = hasSim;
    }
    if (_166)
    {
        float3 _173 = abs(cM.xyz - origM);
        float4 _179;
        if (all(bool3(_173.x < 9.9999997473787516355514526367188e-05f.xxx.x, _173.y < 9.9999997473787516355514526367188e-05f.xxx.y, _173.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
        {
            _179 = origFull;
        }
        else
        {
            _179 = float4(cM.xyz, 1.0f);
        }
        color = _179;
        return;
    }
    float4 cN = resolvedMap.Load(int3(clamp(ip + int2(0, -1), int2(0, 0), maxI), 0));
    float4 cS = resolvedMap.Load(int3(clamp(ip + int2(0, 1), int2(0, 0), maxI), 0));
    float4 cW = resolvedMap.Load(int3(clamp(ip + int2(-1, 0), int2(0, 0), maxI), 0));
    float4 cE = resolvedMap.Load(int3(clamp(ip + int2(1, 0), int2(0, 0), maxI), 0));
    float4 cNW = resolvedMap.Load(int3(clamp(ip + int2(-1, -1), int2(0, 0), maxI), 0));
    float4 cNE = resolvedMap.Load(int3(clamp(ip + int2(1, -1), int2(0, 0), maxI), 0));
    float4 cSW = resolvedMap.Load(int3(clamp(ip + int2(-1, 1), int2(0, 0), maxI), 0));
    float4 cSE = resolvedMap.Load(int3(clamp(ip + int2(1, 1), int2(0, 0), maxI), 0));
    float sMax = max(cM.w, max(max(max(cN.w, cS.w), max(cE.w, cW.w)), max(max(cNW.w, cNE.w), max(cSW.w, cSE.w))));
    if (sMax < 0.02999999932944774627685546875f)
    {
        float3 _302 = abs(cM.xyz - origM);
        float4 _305;
        if (all(bool3(_302.x < 9.9999997473787516355514526367188e-05f.xxx.x, _302.y < 9.9999997473787516355514526367188e-05f.xxx.y, _302.z < 9.9999997473787516355514526367188e-05f.xxx.z)))
        {
            _305 = origFull;
        }
        else
        {
            _305 = float4(cM.xyz, 1.0f);
        }
        color = _305;
        return;
    }
    float3 param = cM.xyz;
    float lM = snowLuma(param);
    float3 param_1 = cN.xyz;
    float lN = snowLuma(param_1);
    float3 param_2 = cS.xyz;
    float lS = snowLuma(param_2);
    float3 param_3 = cW.xyz;
    float lW = snowLuma(param_3);
    float3 param_4 = cE.xyz;
    float lE = snowLuma(param_4);
    float3 param_5 = cNW.xyz;
    float lNW = snowLuma(param_5);
    float3 param_6 = cNE.xyz;
    float lNE = snowLuma(param_6);
    float3 param_7 = cSW.xyz;
    float lSW = snowLuma(param_7);
    float3 param_8 = cSE.xyz;
    float lSE = snowLuma(param_8);
    float lMin = min(lM, min(min(lN, lS), min(lE, lW)));
    float lMax = max(lM, max(max(lN, lS), max(lE, lW)));
    float lRange = lMax - lMin;
    if ((lRange < max(0.0350000001490116119384765625f, lMax * 0.064999997615814208984375f)) || (sMax < 0.039999999105930328369140625f))
    {
        color = float4(cM.xyz, 1.0f);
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
    float gradScaled = 0.25f * max(g1, g2);
    int2 _495;
    if (isHorz)
    {
        _495 = int2(0, is1Steeper ? (-1) : 1);
    }
    else
    {
        _495 = int2(is1Steeper ? (-1) : 1, 0);
    }
    int2 stepPerp = _495;
    bool2 _509 = isHorz.xx;
    int2 stepTan = int2(_509.x ? int2(1, 0).x : int2(0, 1).x, _509.y ? int2(1, 0).y : int2(0, 1).y);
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
            int2 pN = ip - (stepTan * s.xx);
            float3 param_9 = resolvedMap.Load(int3(clamp(pN, int2(0, 0), maxI), 0)).xyz;
            float3 param_10 = resolvedMap.Load(int3(clamp(pN + stepPerp, int2(0, 0), maxI), 0)).xyz;
            float aN = 0.5f * (snowLuma(param_9) + snowLuma(param_10));
            lEndN = aN - lAvg;
            if (abs(lEndN) >= gradScaled)
            {
                doneN = true;
                distN = s;
            }
        }
        if (!doneP)
        {
            int2 pP = ip + (stepTan * s.xx);
            float3 param_11 = resolvedMap.Load(int3(clamp(pP, int2(0, 0), maxI), 0)).xyz;
            float3 param_12 = resolvedMap.Load(int3(clamp(pP + stepPerp, int2(0, 0), maxI), 0)).xyz;
            float aP = 0.5f * (snowLuma(param_11) + snowLuma(param_12));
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
    float _660;
    if (goodSpan)
    {
        _660 = max(0.0f, 0.5f - (dMin / spanLen));
    }
    else
    {
        _660 = 0.0f;
    }
    float edgeBlend = _660;
    float avg9 = (((((2.0f * (((lN + lS) + lE) + lW)) + lNW) + lNE) + lSW) + lSE) / 12.0f;
    float subpix = clamp(abs(avg9 - lM) / max(lRange, 9.9999997473787516355514526367188e-05f), 0.0f, 1.0f);
    subpix = smoothstep(0.0f, 1.0f, subpix);
    float subpixAA = (0.64999997615814208984375f * subpix) * subpix;
    int2 perpPx = clamp(ip + stepPerp, int2(0, 0), maxI);
    bool _722;
    if (hasSim)
    {
        _722 = simMap.Load(int3(perpPx, 0)).x > 0.5f;
    }
    else
    {
        _722 = hasSim;
    }
    bool perpSim = _722;
    float _725;
    if (perpSim)
    {
        _725 = 0.0f;
    }
    else
    {
        _725 = max(edgeBlend, subpixAA) * smoothstep(0.039999999105930328369140625f, 0.180000007152557373046875f, sMax);
    }
    float finalBlend = _725;
    float3 _741;
    if (stepPerp.y < 0)
    {
        _741 = cN.xyz;
    }
    else
    {
        float3 _750;
        if (stepPerp.y > 0)
        {
            _750 = cS.xyz;
        }
        else
        {
            float3 _759;
            if (stepPerp.x < 0)
            {
                _759 = cW.xyz;
            }
            else
            {
                _759 = cE.xyz;
            }
            _750 = _759;
        }
        _741 = _750;
    }
    float3 perpCol = _741;
    float3 param_13 = cM.xyz;
    float3 param_14 = perpCol;
    float param_15 = clamp(finalBlend, 0.0f, 0.7200000286102294921875f);
    color = float4(mixPerceptual(param_13, param_14, param_15), 1.0f);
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
