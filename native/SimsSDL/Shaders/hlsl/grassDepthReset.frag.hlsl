Texture2D<float4> drawnDepth : register(t0, space2);
SamplerState _drawnDepth_sampler : register(s0, space2);

static float4 gl_FragCoord;
static float gl_FragDepth;
static float4 inDetail;
static float4 inColor;
static float2 inCoordinate;
static float4 inLight;
static float4 inDark;
static float4 inTint;
static float inGrass;

struct SPIRV_Cross_Input
{
    float4 inColor : TEXCOORD0;
    float2 inCoordinate : TEXCOORD1;
    float4 inLight : TEXCOORD2;
    float4 inDark : TEXCOORD3;
    float4 inTint : TEXCOORD4;
    float inGrass : TEXCOORD5;
    nointerpolation float4 inDetail : TEXCOORD6;
    float4 gl_FragCoord : SV_Position;
};

struct SPIRV_Cross_Output
{
    float gl_FragDepth : SV_Depth;
};

void frag_main()
{
    float depth = drawnDepth.Load(int3(int2(gl_FragCoord.xy), 0)).x;
    bool _36 = depth < inDetail.z;
    bool _45;
    if (!_36)
    {
        _45 = depth > inDetail.w;
    }
    else
    {
        _45 = _36;
    }
    if (_45)
    {
        discard;
    }
    gl_FragDepth = 1.0f;
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    inDetail = stage_input.inDetail;
    inColor = stage_input.inColor;
    inCoordinate = stage_input.inCoordinate;
    inLight = stage_input.inLight;
    inDark = stage_input.inDark;
    inTint = stage_input.inTint;
    inGrass = stage_input.inGrass;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_FragDepth = gl_FragDepth;
    return stage_output;
}
