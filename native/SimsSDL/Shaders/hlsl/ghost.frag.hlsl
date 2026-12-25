Texture2D<float4> art : register(t0, space2);
SamplerState _art_sampler : register(s0, space2);

static float2 inUV;
static float4 inTint;
static float4 color;
static float inOpacity;
static float4 inDepthInterval;

struct SPIRV_Cross_Input
{
    float2 inUV : TEXCOORD0;
    nointerpolation float4 inTint : TEXCOORD1;
    nointerpolation float4 inDepthInterval : TEXCOORD2;
    nointerpolation float inOpacity : TEXCOORD3;
};

struct SPIRV_Cross_Output
{
    float4 color : SV_Target0;
};

float3 toSrgb(float3 c)
{
    return lerp(c * 12.9200000762939453125f, (pow(max(c, 0.003130800090730190277099609375f.xxx), 0.4166666567325592041015625f.xxx) * 1.05499994754791259765625f) - 0.054999999701976776123046875f.xxx, step(0.003130800090730190277099609375f.xxx, c));
}

float3 toLinear(float3 c)
{
    return lerp(c / 12.9200000762939453125f.xxx, pow((c + 0.054999999701976776123046875f.xxx) / 1.05499994754791259765625f.xxx, 2.400000095367431640625f.xxx), step(0.040449999272823333740234375f.xxx, c));
}

float3 unplaceable(float3 c)
{
    float3 param = clamp(c, 0.0f.xxx, 1.0f.xxx);
    float grey = dot(toSrgb(param), 0.300000011920928955078125f.xxx);
    float3 param_1 = float3(min(grey + 0.18823529779911041259765625f, 1.0f), grey, grey);
    return toLinear(param_1);
}

void frag_main()
{
    float4 sampled = art.Sample(_art_sampler, inUV);
    bool _103 = inTint.y < 0.5f;
    bool _110;
    if (_103)
    {
        _110 = sampled.w > 0.0f;
    }
    else
    {
        _110 = _103;
    }
    if (_110)
    {
        float3 param = sampled.xyz / sampled.w.xxx;
        float _122 = sampled.w;
        float3 _123 = unplaceable(param) * _122;
        sampled.x = _123.x;
        sampled.y = _123.y;
        sampled.z = _123.z;
    }
    color = sampled * inOpacity;
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    inUV = stage_input.inUV;
    inTint = stage_input.inTint;
    inOpacity = stage_input.inOpacity;
    inDepthInterval = stage_input.inDepthInterval;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.color = color;
    return stage_output;
}
