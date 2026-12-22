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

Texture2D<float4> resolvedMap : register(t0, space2);
SamplerState _resolvedMap_sampler : register(s0, space2);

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

float dbgLuma(float3 c)
{
    return dot(c, float3(0.2989999949932098388671875f, 0.58700001239776611328125f, 0.114000000059604644775390625f));
}

void frag_main()
{
    int2 ip = int2(floor(gl_FragCoord.xy));
    int2 maxI = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    float4 cM = resolvedMap.Load(int3(clamp(ip, int2(0, 0), maxI), 0));
    bool _71 = ip.x > maxI.x;
    bool _81;
    if (!_71)
    {
        _81 = ip.y > maxI.y;
    }
    else
    {
        _81 = _71;
    }
    if (_81)
    {
        color = cM;
        return;
    }
    float3 cN = resolvedMap.Load(int3(clamp(ip + int2(0, -1), int2(0, 0), maxI), 0)).xyz;
    float3 cS = resolvedMap.Load(int3(clamp(ip + int2(0, 1), int2(0, 0), maxI), 0)).xyz;
    float3 cW = resolvedMap.Load(int3(clamp(ip + int2(-1, 0), int2(0, 0), maxI), 0)).xyz;
    float3 cE = resolvedMap.Load(int3(clamp(ip + int2(1, 0), int2(0, 0), maxI), 0)).xyz;
    float3 param = cM.xyz;
    float lM = dbgLuma(param);
    float3 param_1 = cN;
    float lN = dbgLuma(param_1);
    float3 param_2 = cS;
    float lS = dbgLuma(param_2);
    float3 param_3 = cW;
    float lW = dbgLuma(param_3);
    float3 param_4 = cE;
    float lE = dbgLuma(param_4);
    float lMin = min(lM, min(min(lN, lS), min(lE, lW)));
    float lMax = max(lM, max(max(lN, lS), max(lE, lW)));
    float lRange = lMax - lMin;
    if (lRange < 0.02199999988079071044921875f)
    {
        color = cM;
        return;
    }
    float3 param_5 = resolvedMap.Load(int3(clamp(ip + int2(-1, -1), int2(0, 0), maxI), 0)).xyz;
    float lNW = dbgLuma(param_5);
    float3 param_6 = resolvedMap.Load(int3(clamp(ip + int2(1, -1), int2(0, 0), maxI), 0)).xyz;
    float lNE = dbgLuma(param_6);
    float3 param_7 = resolvedMap.Load(int3(clamp(ip + int2(-1, 1), int2(0, 0), maxI), 0)).xyz;
    float lSW = dbgLuma(param_7);
    float3 param_8 = resolvedMap.Load(int3(clamp(ip + int2(1, 1), int2(0, 0), maxI), 0)).xyz;
    float lSE = dbgLuma(param_8);
    float edgeHorz = (abs((((-2.0f) * lW) + lNW) + lSW) + (2.0f * abs((((-2.0f) * lM) + lN) + lS))) + abs((((-2.0f) * lE) + lNE) + lSE);
    float edgeVert = (abs((((-2.0f) * lN) + lNW) + lNE) + (2.0f * abs((((-2.0f) * lM) + lW) + lE))) + abs((((-2.0f) * lS) + lSW) + lSE);
    bool isHorz = edgeHorz >= edgeVert;
    float l1 = isHorz ? lN : lW;
    float l2 = isHorz ? lS : lE;
    float g1 = abs(l1 - lM);
    float g2 = abs(l2 - lM);
    bool is1Steeper = g1 >= g2;
    float gradScaled = 0.25f * max(g1, g2);
    int2 _319;
    if (isHorz)
    {
        _319 = int2(0, is1Steeper ? (-1) : 1);
    }
    else
    {
        _319 = int2(is1Steeper ? (-1) : 1, 0);
    }
    int2 stepPerp = _319;
    bool2 _333 = isHorz.xx;
    int2 stepTan = int2(_333.x ? int2(1, 0).x : int2(0, 1).x, _333.y ? int2(1, 0).y : int2(0, 1).y);
    float lAvg = 0.5f * (lM + (is1Steeper ? l1 : l2));
    float lEndN = lAvg;
    float lEndP = lAvg;
    bool doneN = false;
    bool doneP = false;
    int distN = 9;
    int distP = 9;
    for (int s = 1; s <= 8; s++)
    {
        if (!doneN)
        {
            int2 pN = ip - (stepTan * s.xx);
            float3 param_9 = resolvedMap.Load(int3(clamp(pN, int2(0, 0), maxI), 0)).xyz;
            float3 param_10 = resolvedMap.Load(int3(clamp(pN + stepPerp, int2(0, 0), maxI), 0)).xyz;
            float aN = 0.5f * (dbgLuma(param_9) + dbgLuma(param_10));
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
            float aP = 0.5f * (dbgLuma(param_11) + dbgLuma(param_12));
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
    float _485;
    if (goodSpan)
    {
        _485 = max(0.0f, 0.5f - (dMin / spanLen));
    }
    else
    {
        _485 = 0.0f;
    }
    float edgeBlend = _485;
    float avg9 = (((((2.0f * (((lN + lS) + lE) + lW)) + lNW) + lNE) + lSW) + lSE) / 12.0f;
    float subpix = clamp(abs(avg9 - lM) / max(lRange, 9.9999997473787516355514526367188e-05f), 0.0f, 1.0f);
    subpix = smoothstep(0.0f, 1.0f, subpix);
    float subpixAA = (0.7200000286102294921875f * subpix) * subpix;
    float finalBlend = clamp(max(edgeBlend, subpixAA), 0.0f, 0.75f);
    float3 _543;
    if (stepPerp.y < 0)
    {
        _543 = cN;
    }
    else
    {
        float3 _551;
        if (stepPerp.y > 0)
        {
            _551 = cS;
        }
        else
        {
            bool3 _562 = (stepPerp.x < 0).xxx;
            _551 = float3(_562.x ? cW.x : cE.x, _562.y ? cW.y : cE.y, _562.z ? cW.z : cE.z);
        }
        _543 = _551;
    }
    float3 perpCol = _543;
    color = float4(lerp(cM.xyz, perpCol, finalBlend.xxx), cM.w);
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
