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

Texture2D<float4> sceneColorMap : register(t2, space2);
SamplerState _sceneColorMap_sampler : register(s2, space2);
Texture2D<float4> aoRawMap : register(t0, space2);
SamplerState _aoRawMap_sampler : register(s0, space2);
Texture2D<float4> closedKeyMap : register(t1, space2);
SamplerState _closedKeyMap_sampler : register(s1, space2);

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
    float _43;
    if (terrain)
    {
        _43 = ((16.0f * key) - local.y) / 40.0f;
    }
    else
    {
        _43 = ((16.0f * key) - local.y) / 52.799999237060546875f;
    }
    float h = _43;
    float _67;
    if (terrain)
    {
        _67 = key;
    }
    else
    {
        _67 = key - (0.800000011920928955078125f * h);
    }
    float s = _67;
    float u = local.x / 32.0f;
    return float3(0.5f * (s + u), 0.5f * (s - u), h);
}

float3 fetchPerceptualRgb(int2 fullPx, bool hasColor)
{
    if (!hasColor)
    {
        return 0.5f.xxx;
    }
    float3 c = sceneColorMap.Load(int3(fullPx, 0)).xyz;
    return sqrt(clamp(c, 0.0f.xxx, 1.0f.xxx));
}

void frag_main()
{
    uint _155_dummy_parameter;
    int2 aoSize = int2(spvTextureSize(aoRawMap, uint(0), _155_dummy_parameter));
    float2 invAoSize = 1.0f.xx / float2(max(aoSize, int2(1, 1)));
    float2 uv = gl_FragCoord.xy * invAoSize;
    float _178;
    if (ambient_extent.w > 0.5f)
    {
        _178 = ambient_extent.w;
    }
    else
    {
        _178 = 1.0f;
    }
    float ambScale = _178;
    float scale = max(ambient_view.z, 0.25f);
    float strideAo = max(1.0f, scale / ambScale);
    float2 checkSpan = (2.5f * strideAo).xx * invAoSize;
    float c0 = aoRawMap.Sample(_aoRawMap_sampler, uv).x;
    float c1 = aoRawMap.Sample(_aoRawMap_sampler, uv + float2(-checkSpan.x, -checkSpan.y)).x;
    float c2 = aoRawMap.Sample(_aoRawMap_sampler, uv + float2(checkSpan.x, -checkSpan.y)).x;
    float c3 = aoRawMap.Sample(_aoRawMap_sampler, uv + float2(-checkSpan.x, checkSpan.y)).x;
    float c4 = aoRawMap.Sample(_aoRawMap_sampler, uv + float2(checkSpan.x, checkSpan.y)).x;
    if (min(c0, min(min(c1, c2), min(c3, c4))) >= 0.995999991893768310546875f)
    {
        color = 1.0f.xxxx;
        return;
    }
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    bool _287 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _298;
    if (!_287)
    {
        _298 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _298 = _287;
    }
    if (_298)
    {
        color = 1.0f.xxxx;
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 hereSplit = closedKeyMap.Load(int3(fullPx, 0)).xy;
    if (hereSplit.x <= (-9000.0f))
    {
        color = 1.0f.xxxx;
        return;
    }
    float2 hereScene = ((float2(fullPx) + 0.5f.xx) - ambient_view.xy) / scale.xx;
    float hereKey = hereSplit.x + hereSplit.y;
    float2 param_2 = hereScene;
    float param_3 = hereKey;
    bool param_4 = false;
    float2 param_5 = ambient_frame.xy;
    float3 hereLot = lotPoint(param_2, param_3, param_4, param_5);
    uint _365_dummy_parameter;
    bool hasColor = int2(spvTextureSize(sceneColorMap, uint(0), _365_dummy_parameter)).x > 1;
    int2 param_6 = fullPx;
    bool param_7 = hasColor;
    float3 hereRgb = fetchPerceptualRgb(param_6, param_7);
    float sum = 0.0f;
    float wSum = 0.0f;
    for (int oy = -3; oy <= 3; oy++)
    {
        for (int ox = -3; ox <= 3; ox++)
        {
            float2 sceneOff = float2(float(ox), float(oy));
            float r2 = dot(sceneOff, sceneOff);
            if (r2 > 10.5f)
            {
                continue;
            }
            float gW = exp((-r2) / 4.19999980926513671875f);
            if ((ox == 0) && (oy == 0))
            {
                sum += (c0 * gW);
                wSum += gW;
                continue;
            }
            float2 tapAoCoord = clamp(gl_FragCoord.xy + (sceneOff * strideAo), 0.5f.xx, float2(aoSize) - 0.5f.xx);
            float2 param_8 = tapAoCoord - 0.5f.xx;
            float param_9 = ambScale;
            int2 tapFull = clamp(int2(floor(termPixel(param_8, param_9) + 0.5f.xx)), int2(0, 0), limitPx);
            float2 tapSplit = closedKeyMap.Load(int3(tapFull, 0)).xy;
            if (tapSplit.x <= (-9000.0f))
            {
                continue;
            }
            float2 tapScene = ((float2(tapFull) + 0.5f.xx) - ambient_view.xy) / scale.xx;
            float2 param_10 = tapScene;
            float param_11 = tapSplit.x + tapSplit.y;
            bool param_12 = false;
            float2 param_13 = ambient_frame.xy;
            float3 tapLot = lotPoint(param_10, param_11, param_12, param_13);
            float lotDist = length(tapLot - hereLot);
            float tapVal = aoRawMap.Sample(_aoRawMap_sampler, tapAoCoord * invAoSize).x;
            float edgeW = 1.0f;
            if (lotDist > 0.1599999964237213134765625f)
            {
                int2 param_14 = tapFull;
                bool param_15 = hasColor;
                float3 tapRgb = fetchPerceptualRgb(param_14, param_15);
                float rgbDist = length(tapRgb - hereRgb);
                float colorW = exp((-rgbDist) / 0.1599999964237213134765625f);
                float aaCore = exp((-r2) / 2.2000000476837158203125f) * (1.0f - smoothstep(0.2800000011920928955078125f, 0.62000000476837158203125f, lotDist));
                float creaseW = max(colorW * (1.0f - smoothstep(0.37999999523162841796875f, 0.7200000286102294921875f, lotDist)), 0.519999980926513671875f * aaCore);
                edgeW = lerp(1.0f, creaseW, smoothstep(0.1599999964237213134765625f, 0.319999992847442626953125f, lotDist));
            }
            float w = gW * edgeW;
            sum += (tapVal * w);
            wSum += w;
        }
    }
    float _581;
    if (wSum > 9.9999997473787516355514526367188e-05f)
    {
        _581 = sum / wSum;
    }
    else
    {
        _581 = c0;
    }
    float filtered = _581;
    color = float4(clamp(filtered, 0.0f, 1.0f), 0.0f, 0.0f, 1.0f);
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
