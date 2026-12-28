static float gl_FragDepth;
static float4 inDetail;
static float inGrass;
static float4 inLight;
static float4 inDark;
static float4 color;
static float4 inTint;
static float2 inCoordinate;
static float4 inColor;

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

float3 toLinear(float3 c)
{
    return lerp(c / 12.9200000762939453125f.xxx, pow((c + 0.054999999701976776123046875f.xxx) / 1.05499994754791259765625f.xxx, 2.400000095367431640625f.xxx), step(0.040449999272823333740234375f.xxx, c));
}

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

float rand01(int2 _point, uint salt)
{
    int2 param = _point;
    uint param_1 = salt;
    return float(hash(param, param_1) & 16777215u) * 5.9604644775390625e-08f;
}

void frag_main()
{
    int detail = int(inDetail.x + 0.5f);
    int zoom = clamp(int(inDetail.y + 0.5f), 1, 3);
    gl_FragDepth = 1.0f;
    float value = 127.0f - (inGrass * 255.0f);
    float growth = clamp((value + 73.0f) / 158.0f, 0.0f, 1.0f);
    float greenness = (smoothstep(0.004999999888241291046142578125f, 0.0320000015199184417724609375f, inLight.y - inLight.x) * smoothstep(0.07999999821186065673828125f, 0.180000007152557373046875f, inLight.y - inLight.z)) * growth;
    float3 lightCol = clamp(lerp(inLight.xyz, (inLight.xyz * float3(0.949999988079071044921875f, 1.03999996185302734375f, 0.959999978542327880859375f)) + float3(0.0f, 0.00999999977648258209228515625f, 0.00200000009499490261077880859375f), (0.60000002384185791015625f * greenness).xxx), 0.0f.xxx, 1.0f.xxx);
    float3 darkCol = clamp(lerp(inDark.xyz, inDark.xyz * float3(0.930000007152557373046875f, 1.0299999713897705078125f, 0.959999978542327880859375f), (0.60000002384185791015625f * greenness).xxx), 0.0f.xxx, 1.0f.xxx);
    if (detail <= 0)
    {
        float3 param = lightCol;
        color = float4(toLinear(param) * inTint.xyz, 1.0f);
        return;
    }
    float _224;
    if (detail == 1)
    {
        _224 = lerp(300.0f, 800.0f, growth);
    }
    else
    {
        _224 = lerp(500.0f, 1200.0f, growth);
    }
    float count = _224;
    float density = count / 1024.0f;
    float cell = (zoom == 1) ? 2.0f : 1.0f;
    float2 p = inCoordinate / cell.xx;
    float2 fw = fwidth(p);
    float depthSlope = clamp(ddy(inDark.w) / ddy(inCoordinate.y), -0.0005000000237487256526947021484375f, 0.0f);
    float2 edgeRate = max((-ddy(inColor.xy)) / ddy(inCoordinate.y).xx, 9.9999997473787516355514526367188e-06f.xx);
    float2 edge = inColor.xy / edgeRate;
    float _292;
    if (inLight.w < 0.0f)
    {
        _292 = min(edge.x, edge.y);
    }
    else
    {
        _292 = 0.0f;
    }
    float lawnDistance = _292;
    int2 grainCell = int2(floor(inCoordinate * 1.5f));
    int2 param_1 = grainCell;
    uint param_2 = 91u;
    float fineGrain = (rand01(param_1, param_2) - 0.5f) * 0.04500000178813934326171875f;
    float bedShade = (0.119999997317790985107421875f * density) + fineGrain;
    float3 turfSrgb = clamp(lerp(lightCol, darkCol, bedShade.xxx), 0.0f.xxx, 1.0f.xxx);
    float bladeLod = 1.0f - smoothstep(0.699999988079071044921875f, 1.39999997615814208984375f, fw.x);
    float granLod = 1.0f - smoothstep(0.85000002384185791015625f, 1.75f, max(fw.x, fw.y));
    float snowOrSand = smoothstep(0.23999999463558197021484375f, 0.3400000035762786865234375f, inLight.z) * smoothstep(0.100000001490116119384765625f, 0.20000000298023223876953125f, inDark.z);
    float bareSoil = smoothstep(0.1599999964237213134765625f, 0.23000000417232513427734375f, (inLight.x - inLight.y) / max(inLight.x, 0.0500000007450580596923828125f)) * smoothstep(0.0500000007450580596923828125f, 0.1500000059604644775390625f, inLight.x - inLight.z);
    float granularTerrain = max(snowOrSand, bareSoil);
    if (granularTerrain < 0.9900000095367431640625f)
    {
        int2 param_3 = int2(floor(p));
        uint param_4 = 17u;
        float grain = rand01(param_3, param_4);
        float coverage = 1.0f - exp(-density);
        float _409;
        if (grain < coverage)
        {
            int2 param_5 = int2(floor(p));
            uint param_6 = 18u;
            _409 = rand01(param_5, param_6) * 0.4699999988079071044921875f;
        }
        else
        {
            _409 = fineGrain;
        }
        float fleck = _409;
        float3 shortGrass = lerp(turfSrgb, lerp(lightCol, darkCol, fleck.xxx), 0.680000007152557373046875f.xxx);
        if (zoom < 3)
        {
            turfSrgb = shortGrass;
        }
        else
        {
            int baseX = int(floor(p.x));
            float aa = max(fw.x * 0.4799999892711639404296875f, 0.070000000298023223876953125f);
            float flow = 0.12999999523162841796875f * sin((p.x * 0.085000000894069671630859375f) + (0.75f * sin(p.y * 0.104999996721744537353515625f)));
            float _472;
            if (detail == 2)
            {
                _472 = (density * 0.300000011920928955078125f) * growth;
            }
            else
            {
                _472 = 0.0f;
            }
            float second = _472;
            float closestRise = 0.0f;
            float _546;
            for (int i = -1; i <= 1; i++)
            {
                int column = baseX + i;
                int2 param_7 = int2(column, 0);
                uint param_8 = 73u;
                float shift = rand01(param_7, param_8);
                int row = int(floor(p.y + shift));
                for (int dy = 0; dy <= 2; dy++)
                {
                    int2 rc = int2(column, row + dy);
                    for (int b = 0; b < detail; b++)
                    {
                        uint salt = uint(b) * 37u;
                        int2 param_9 = rc;
                        uint param_10 = 1u + salt;
                        if (b == 0)
                        {
                            _546 = density - second;
                        }
                        else
                        {
                            _546 = second;
                        }
                        if (rand01(param_9, param_10) >= _546)
                        {
                            continue;
                        }
                        int2 param_11 = rc;
                        uint param_12 = 3u + salt;
                        float rise = ((float(rc.y) + rand01(param_11, param_12)) - shift) - p.y;
                        int2 param_13 = rc;
                        uint param_14 = 4u + salt;
                        float h = lerp(1.5f, 2.0f, rand01(param_13, param_14)) * lerp(0.7200000286102294921875f, 1.0f, smoothstep(0.0f, 0.449999988079071044921875f, growth));
                        if ((rise <= 0.0f) || (rise >= h))
                        {
                            continue;
                        }
                        float t = rise / h;
                        int2 param_15 = rc;
                        uint param_16 = 5u + salt;
                        float lean = ((rand01(param_15, param_16) - 0.5f) * 0.36000001430511474609375f) + flow;
                        int2 param_17 = rc;
                        uint param_18 = 2u + salt;
                        float spineX = (float(rc.x) + rand01(param_17, param_18)) + ((lean * t) * t);
                        float halfW = lerp(0.3400000035762786865234375f, 0.100000001490116119384765625f, t * t);
                        float cov = 1.0f - smoothstep(halfW - aa, halfW + aa, abs(p.x - spineX));
                        if (cov <= 0.004999999888241291046142578125f)
                        {
                            continue;
                        }
                        int2 param_19 = rc;
                        uint param_20 = 6u + salt;
                        float shade = (lerp(0.0599999986588954925537109375f, 0.430000007152557373046875f, rand01(param_19, param_20)) + 0.14000000059604644775390625f) - (0.2599999904632568359375f * t);
                        turfSrgb = lerp(turfSrgb, lerp(lightCol, darkCol, shade.xxx), cov.xxx);
                        if ((((cov * bladeLod) * (1.0f - granularTerrain)) > 0.5f) && (rise > closestRise))
                        {
                            closestRise = rise;
                        }
                    }
                }
            }
            turfSrgb = lerp(shortGrass, turfSrgb, bladeLod.xxx);
            bool _714 = (closestRise > 0.125f) && (closestRise >= lawnDistance);
            bool _721;
            if (_714)
            {
                _721 = inDark.w < 0.999000012874603271484375f;
            }
            else
            {
                _721 = _714;
            }
            if (_721)
            {
                float bladeDepth = inDark.w + (closestRise * (depthSlope - 6.1237245972733944654464721679688e-05f));
                gl_FragDepth = lerp(inDetail.z, inDetail.w, clamp(bladeDepth, 0.0f, 1.0f));
            }
        }
    }
    if (granularTerrain > 0.00999999977648258209228515625f)
    {
        int2 gPix = int2(floor(inCoordinate * 2.0f));
        int2 gCoarse = int2(floor(inCoordinate * 1.0f));
        int2 param_21 = gPix;
        uint param_22 = 131u;
        float g1 = rand01(param_21, param_22);
        int2 param_23 = gCoarse;
        uint param_24 = 157u;
        float g2 = rand01(param_23, param_24);
        float gBlend = lerp(0.0599999986588954925537109375f, lerp(0.0199999995529651641845703125f, 0.119999997317790985107421875f, (0.550000011920928955078125f * g1) + (0.449999988079071044921875f * g2)), granLod);
        float3 granularSrgb = clamp(lerp(lightCol, darkCol, (gBlend * lerp(0.75f, 1.0499999523162841796875f, 1.0f - growth)).xxx), 0.0f.xxx, 1.0f.xxx);
        turfSrgb = lerp(turfSrgb, granularSrgb, granularTerrain.xxx);
    }
    float3 param_25 = turfSrgb;
    color = float4(toLinear(param_25) * inTint.xyz, 1.0f);
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    inDetail = stage_input.inDetail;
    inGrass = stage_input.inGrass;
    inLight = stage_input.inLight;
    inDark = stage_input.inDark;
    inTint = stage_input.inTint;
    inCoordinate = stage_input.inCoordinate;
    inColor = stage_input.inColor;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_FragDepth = gl_FragDepth;
    stage_output.color = color;
    return stage_output;
}
