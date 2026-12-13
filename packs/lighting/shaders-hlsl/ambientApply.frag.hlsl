static const uint _428[25] = { 7399u, 15855u, 32767u, 31710u, 29596u, 236775u, 507375u, 1048575u, 1014750u, 947100u, 7576807u, 16236015u, 33554431u, 32472030u, 30307228u, 7576800u, 16236000u, 33554400u, 32472000u, 30307200u, 7576576u, 16235520u, 33553408u, 32471040u, 30306304u };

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
    float4 ambient_lamps[16] : packoffset(c12);
    float4 ambient_skyExtra : packoffset(c28);
    float4 ambient_shadowView : packoffset(c29);
    float4 ambient_dynShadowBounds : packoffset(c30);
    float4 ambient_voxShadowBounds : packoffset(c31);
    float4 ambient_roofShadowBounds : packoffset(c32);
    float4 ambient_casterZBounds : packoffset(c33);
    float4 ambient_sceneryShadowView : packoffset(c34);
};

Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);
Texture2D<float4> sceneColorMap : register(t2, space2);
SamplerState _sceneColorMap_sampler : register(s2, space2);
Texture2D<float4> lightMap : register(t0, space2);
SamplerState _lightMap_sampler : register(s0, space2);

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

float3 edgeBlendedLight(int2 pixel, float3 light)
{
    int2 limit = int2(ambient_extent.xy) - int2(1, 1);
    float frontD = 2.0f;
    float backD = -1.0f;
    float depths[25];
    for (int i = 0; i < 25; i++)
    {
        int2 tap = clamp(pixel + int2((i % 5) - 2, (i / 5) - 2), int2(0, 0), limit);
        depths[i] = depthMap.Load(int3(tap, 0)).x;
        frontD = min(frontD, depths[i]);
        backD = max(backD, depths[i]);
    }
    if ((backD - frontD) < 0.000600000028498470783233642578125f)
    {
        return light;
    }
    float mid = 0.5f * (frontD + backD);
    uint frontMask = 0u;
    for (int i_1 = 0; i_1 < 25; i_1++)
    {
        if (depths[i_1] < mid)
        {
            frontMask |= (1u << uint(i_1));
        }
    }
    float3 front = 0.0f.xxx;
    float3 back = 0.0f.xxx;
    float frontCount = 0.0f;
    float backCount = 0.0f;
    float3 colors[25];
    for (int i_2 = 0; i_2 < 25; i_2++)
    {
        colors[i_2] = sceneColorMap.Load(int3(clamp(pixel + int2((i_2 % 5) - 2, (i_2 / 5) - 2), int2(0, 0), limit), 0)).xyz;
        if (i_2 == 12)
        {
            continue;
        }
        if (depths[i_2] < mid)
        {
            front += colors[i_2];
            frontCount += 1.0f;
        }
        else
        {
            back += colors[i_2];
            backCount += 1.0f;
        }
    }
    if ((frontCount < 1.0f) || (backCount < 1.0f))
    {
        return light;
    }
    front /= frontCount.xxx;
    back /= backCount.xxx;
    float3 across = front - back;
    float acrossLength = dot(across, across);
    if (acrossLength < 9.9999997473787516355514526367188e-05f)
    {
        return light;
    }
    float minT = 1000000000.0f;
    float maxT = -1000000000.0f;
    int frontTap = -1;
    int backTap = -1;
    for (int i_3 = 0; i_3 < 25; i_3++)
    {
        if (i_3 == 12)
        {
            continue;
        }
        float t = dot(colors[i_3] - back, across) / acrossLength;
        if (depths[i_3] < mid)
        {
            if (t > maxT)
            {
                maxT = t;
                frontTap = i_3;
            }
        }
        else
        {
            if (t < minT)
            {
                minT = t;
                backTap = i_3;
            }
        }
    }
    float3 pureFront = 0.0f.xxx;
    float3 pureBack = 0.0f.xxx;
    float pureFrontCount = 0.0f;
    float pureBackCount = 0.0f;
    uint _394;
    for (int i_4 = 0; i_4 < 25; i_4++)
    {
        if (i_4 == 12)
        {
            continue;
        }
        bool isFront = depths[i_4] < mid;
        if (isFront)
        {
            _394 = ~frontMask;
        }
        else
        {
            _394 = frontMask;
        }
        if ((_394 & _428[i_4]) != 0u)
        {
            continue;
        }
        if (isFront)
        {
            pureFront += colors[i_4];
            pureFrontCount += 1.0f;
        }
        else
        {
            pureBack += colors[i_4];
            pureBackCount += 1.0f;
        }
    }
    bool frontFallback = pureFrontCount < 1.0f;
    bool backFallback = pureBackCount < 1.0f;
    for (int i_5 = 0; i_5 < 25; i_5++)
    {
        if (i_5 == 12)
        {
            continue;
        }
        float t_1 = dot(colors[i_5] - back, across) / acrossLength;
        if (depths[i_5] < mid)
        {
            bool _503;
            if (frontFallback)
            {
                _503 = t_1 >= (maxT - 0.1500000059604644775390625f);
            }
            else
            {
                _503 = frontFallback;
            }
            if (_503)
            {
                pureFront += colors[i_5];
                pureFrontCount += 1.0f;
            }
        }
        else
        {
            bool _521;
            if (backFallback)
            {
                _521 = t_1 <= (minT + 0.1500000059604644775390625f);
            }
            else
            {
                _521 = backFallback;
            }
            if (_521)
            {
                pureBack += colors[i_5];
                pureBackCount += 1.0f;
            }
        }
    }
    front = pureFront / pureFrontCount.xxx;
    back = pureBack / pureBackCount.xxx;
    float3 here = colors[12];
    across = front - back;
    acrossLength = dot(across, across);
    if (acrossLength < 9.9999997473787516355514526367188e-05f)
    {
        return light;
    }
    float coverage = clamp(dot(here - back, across) / acrossLength, 0.0f, 1.0f);
    bool hereIsFront = depths[12] < mid;
    int2 frontPx = clamp(pixel + int2((frontTap % 5) - 2, (frontTap / 5) - 2), int2(0, 0), limit);
    int2 backPx = clamp(pixel + int2((backTap % 5) - 2, (backTap / 5) - 2), int2(0, 0), limit);
    float3 frontLight = light;
    float3 backLight = light;
    if (hereIsFront)
    {
        backLight = lightMap.Load(int3(backPx, 0)).xyz;
    }
    else
    {
        frontLight = lightMap.Load(int3(frontPx, 0)).xyz;
    }
    float3 lit = ((front * coverage) * frontLight) + ((back * (1.0f - coverage)) * backLight);
    float3 blended = lit / max(here, 0.001000000047497451305389404296875f.xxx);
    return clamp(blended, min(frontLight, backLight), max(frontLight, backLight));
}

float ignBlur(float2 pixel)
{
    return frac(52.98291778564453125f * frac(dot(pixel, float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))));
}

float3 ditherOut(inout float3 c, int2 pixel, int cls)
{
    c = clamp(c, 0.0f.xxx, 1.0f.xxx);
    if (cls == 2)
    {
        return c;
    }
    float2 cell = float2(pixel);
    float2 param = cell + float2(5.0f, 13.0f);
    float2 param_1 = cell + float2(29.0f, 47.0f);
    float tri = (ignBlur(param) + ignBlur(param_1)) - 1.0f;
    float3 stepLin = lerp(0.000303526991046965122222900390625f.xxx, (pow(max(c, 0.003130800090730190277099609375f.xxx), 0.545000016689300537109375f.xxx) * 2.2000000476837158203125f) / 255.0f.xxx, step(0.003130800090730190277099609375f.xxx, c));
    return clamp(c + (stepLin * (tri * 0.2199999988079071044921875f)), 0.0f.xxx, 1.0f.xxx);
}

void frag_main()
{
    int2 pixel = int2(gl_FragCoord.xy);
    float4 resolved = lightMap.Load(int3(pixel, 0));
    if (resolved.w < 0.0f)
    {
        color = float4(resolved.xyz, 1.0f);
        return;
    }
    int code = int(resolved.w + 0.5f);
    float3 _679;
    if (code >= 4)
    {
        int2 param = pixel;
        float3 param_1 = resolved.xyz;
        _679 = edgeBlendedLight(param, param_1);
    }
    else
    {
        _679 = resolved.xyz;
    }
    float3 light = _679;
    float3 param_2 = light;
    int2 param_3 = pixel;
    int param_4 = code & 3;
    float3 _699 = ditherOut(param_2, param_3, param_4);
    color = float4(_699, 1.0f);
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
