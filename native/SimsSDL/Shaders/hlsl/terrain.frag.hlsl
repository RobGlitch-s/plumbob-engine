static float gl_FragDepth;
static float4 inDetail;
static float2 inCoordinate;
static float4 inDark;
static float4 inColor;
static float4 inLight;
static float inGrass;
static float4 color;
static float4 inTint;

struct SPIRV_Cross_Input
{
    float4 inColor : TEXCOORD0;
    float2 inCoordinate : TEXCOORD1;
    float4 inLight : TEXCOORD2;
    float4 inDark : TEXCOORD3;
    float4 inTint : TEXCOORD4;
    float inGrass : TEXCOORD5;
    nointerpolation float4 inDetail : TEXCOORD6;
};

struct SPIRV_Cross_Output
{
    float4 color : SV_Target0;
    float gl_FragDepth : SV_Depth;
};

uint hash(int2 _point, uint salt)
{
    uint value = ((uint(_point.x) * 2376512323u) ^ (uint(_point.y) * 3625334849u)) ^ (salt * 3407524639u);
    value ^= (value >> uint(16));
    value *= 2146121005u;
    value ^= (value >> uint(15));
    value *= 2221713035u;
    value ^= (value >> uint(16));
    return value;
}

float3 toLinear(float3 c)
{
    return lerp(c / 12.9200000762939453125f.xxx, pow((c + 0.054999999701976776123046875f.xxx) / 1.05499994754791259765625f.xxx, 2.400000095367431640625f.xxx), step(0.040449999272823333740234375f.xxx, c));
}

void frag_main()
{
    int detail = int(inDetail.x + 0.5f);
    int zoom = clamp(int(inDetail.y + 0.5f), 1, 3);
    float2 artCoord = (inCoordinate * float(1 << zoom)) * 0.25f;
    int2 pixel = int2(floor(artCoord));
    float2 fw = fwidth(artCoord);
    gl_FragDepth = 1.0f;
    float depthSlope = clamp(ddy(inDark.w) / ddy(inCoordinate.y), -0.0005000000237487256526947021484375f, 0.0f);
    float2 edgeRate = max((-ddy(inColor.xy)) / ddy(inCoordinate.y).xx, 9.9999997473787516355514526367188e-06f.xx);
    float2 edge = inColor.xy / edgeRate;
    float _165;
    if (inLight.w < 0.0f)
    {
        _165 = min(edge.x, edge.y);
    }
    else
    {
        _165 = 0.0f;
    }
    float lawnDistance = _165;
    float ditherWeight = 1.0f - smoothstep(0.949999988079071044921875f, 1.85000002384185791015625f, max(fw.x, fw.y));
    int column = pixel.x & 3;
    float _195;
    if ((pixel.y & 1) == 0)
    {
        float _200;
        if (column == 1)
        {
            _200 = -8.0f;
        }
        else
        {
            _200 = (column == 3) ? (-6.0f) : 0.0f;
        }
        _195 = _200;
    }
    else
    {
        float _213;
        if (column == 0)
        {
            _213 = -6.0f;
        }
        else
        {
            _213 = (column == 2) ? (-8.0f) : 0.0f;
        }
        _195 = _213;
    }
    float shade = _195 * ditherWeight;
    if (detail > 0)
    {
        float value = 127.0f - floor((inGrass * 255.0f) + 0.5f);
        float low = (detail == 1) ? 300.0f : 500.0f;
        float high = (detail == 1) ? 800.0f : 1200.0f;
        float _254;
        if (value >= 85.0f)
        {
            _254 = high;
        }
        else
        {
            float _262;
            if (value <= (-73.0f))
            {
                _262 = low;
            }
            else
            {
                _262 = floor(low + (((high - low) * (value + 73.0f)) / 158.0f));
            }
            _254 = _262;
        }
        float count = _254;
        if (zoom == 1)
        {
            count = floor(count / 4.0f);
        }
        float tile = float(16 << zoom);
        float coverage = 1.0f - exp((-count) / ((tile * tile) * 0.25f));
        int tallest = (zoom == 3) ? 4 : 1;
        int _310 = tallest - 1;
        int _346;
        float _383;
        for (int below = _310; below >= 0; below--)
        {
            int2 start = pixel + int2(0, below);
            int2 param = start;
            uint param_1 = 1u;
            if (float(hash(param, param_1) & 16777215u) >= (coverage * 16777216.0f))
            {
                continue;
            }
            int2 param_2 = start;
            uint param_3 = 2u;
            uint random = hash(param_2, param_3);
            if (tallest > 1)
            {
                _346 = tallest - int(random % uint(tallest / 2));
            }
            else
            {
                _346 = tallest;
            }
            int height = _346;
            if (value <= (-73.0f))
            {
                height = max(1, (height - 1));
            }
            if (below >= height)
            {
                continue;
            }
            uint spread = (random >> uint(8)) % 31u;
            if (((random >> uint(16)) & 1u) == 1u)
            {
                _383 = 30.0f - float(spread);
            }
            else
            {
                _383 = 30.0f + float(spread);
            }
            shade = _383;
            if ((zoom == 3) && (value > (-73.0f)))
            {
                shade = clamp((shade + 12.0f) - ((20.0f * float(below)) / float(height - 1)), 0.0f, 60.0f);
                float rise = (float(below) + 0.5f) * 0.5f;
                float rootDistance = (float(start.y + 1) - artCoord.y) * 0.5f;
                if ((inDark.w < 0.999000012874603271484375f) && (rootDistance >= lawnDistance))
                {
                    float bladeDepth = inDark.w + (rise * (depthSlope - 6.1237245972733944654464721679688e-05f));
                    gl_FragDepth = lerp(inDetail.z, inDetail.w, clamp(bladeDepth, 0.0f, 1.0f));
                }
            }
            break;
        }
    }
    float3 ramp = clamp(inLight.xyz + (((inDark.xyz - inLight.xyz) * shade) / 128.0f.xxx), 0.0f.xxx, 1.0f.xxx);
    float3 param_4 = floor((ramp * 255.0f) + 0.5f.xxx) / 255.0f.xxx;
    color = float4(toLinear(param_4) * inTint.xyz, 1.0f);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    inDetail = stage_input.inDetail;
    inCoordinate = stage_input.inCoordinate;
    inDark = stage_input.inDark;
    inColor = stage_input.inColor;
    inLight = stage_input.inLight;
    inGrass = stage_input.inGrass;
    inTint = stage_input.inTint;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_FragDepth = gl_FragDepth;
    stage_output.color = color;
    return stage_output;
}
