struct SpriteAtlasInstance
{
    float4 rect;
    float4 atlas;
    float4 depthInterval;
    float4 tint;
};

static const float2 _54[6] = { 0.0f.xx, float2(1.0f, 0.0f), float2(0.0f, 1.0f), float2(0.0f, 1.0f), float2(1.0f, 0.0f), 1.0f.xx };

cbuffer SpriteAtlasBatch : register(b0, space1)
{
    float4 batch_canvas : packoffset(c0);
    SpriteAtlasInstance batch_instances[63] : packoffset(c1);
};


static float4 gl_Position;
static int gl_VertexIndex;
static float4 outRect;
static float4 outTint;
static float4 outDepthInterval;
static float4 outAtlas;

struct SPIRV_Cross_Input
{
    uint gl_VertexIndex : SV_VertexID;
};

struct SPIRV_Cross_Output
{
    float4 outRect : TEXCOORD0;
    nointerpolation float4 outTint : TEXCOORD1;
    nointerpolation float4 outDepthInterval : TEXCOORD2;
    nointerpolation float4 outAtlas : TEXCOORD3;
    float4 gl_Position : SV_Position;
};

void vert_main()
{
    uint idx = uint(gl_VertexIndex);
    uint _28 = idx / 6u;
    SpriteAtlasInstance inst;
    inst.rect = batch_instances[_28].rect;
    inst.atlas = batch_instances[_28].atlas;
    inst.depthInterval = batch_instances[_28].depthInterval;
    inst.tint = batch_instances[_28].tint;
    float2 uv = _54[idx % 6u];
    if (inst.tint.w < 0.0f)
    {
        inst.rect.x += (((1.0f + inst.tint.w) * inst.rect.w) * (1.0f - uv.y));
        inst.tint.w = 1.0f;
    }
    float2 pixel = inst.rect.xy + (uv * inst.rect.zw);
    gl_Position = float4(((pixel.x / batch_canvas.x) * 2.0f) - 1.0f, 1.0f - ((pixel.y / batch_canvas.y) * 2.0f), 0.0f, 1.0f);
    outRect = float4(inst.rect.xy, 1.0f.xx / inst.rect.zw);
    outTint = inst.tint;
    outDepthInterval = inst.depthInterval;
    outAtlas = inst.atlas;
}

SPIRV_Cross_Output main(SPIRV_Cross_Input stage_input)
{
    gl_VertexIndex = int(stage_input.gl_VertexIndex);
    vert_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_Position = gl_Position;
    stage_output.outRect = outRect;
    stage_output.outTint = outTint;
    stage_output.outDepthInterval = outDepthInterval;
    stage_output.outAtlas = outAtlas;
    return stage_output;
}
