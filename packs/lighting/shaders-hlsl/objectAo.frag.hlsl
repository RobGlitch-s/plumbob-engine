static const float3 _755[40] = { float3(0.0186999998986721038818359375f, 0.0f, 0.1204999983310699462890625f), float3(-0.0399000011384487152099609375f, 0.036499999463558197021484375f, 0.197200000286102294921875f), float3(0.0098999999463558197021484375f, -0.11249999701976776123046875f, 0.312799990177154541015625f), float3(0.11879999935626983642578125f, 0.15489999949932098388671875f, 0.44830000400543212890625f), float3(-0.295700013637542724609375f, -0.052299998700618743896484375f, 0.59619998931884765625f), float3(0.3605000078678131103515625f, -0.22930000722408294677734375f, 0.751699984073638916015625f), float3(-0.0190999992191791534423828125f, 0.07119999825954437255859375f, 0.116800002753734588623046875f), float3(-0.06239999830722808837890625f, -0.120099999010562896728515625f, 0.19529999792575836181640625f), float3(0.2120999991893768310546875f, 0.0773999989032745361328125f, 0.2991000115871429443359375f), float3(-0.3145999908447265625f, 0.12989999353885650634765625f, 0.4165999889373779296875f), float3(0.202199995517730712890625f, -0.432099997997283935546875f, 0.541999995708465576171875f), float3(0.18989999592304229736328125f, 0.6054999828338623046875f, 0.67159998416900634765625f), float3(-0.099200002849102020263671875f, -0.0575000010430812835693359375f, 0.11339999735355377197265625f), float3(0.1960999965667724609375f, -0.04309999942779541015625f, 0.1859000027179718017578125f), float3(-0.18199999630451202392578125f, 0.2587999999523162841796875f, 0.274699985980987548828125f), float3(-0.058600001037120819091796875f, -0.4523999989032745361328125f, 0.3718999922275543212890625f), float3(0.472299993038177490234375f, 0.3980000019073486328125f, 0.473100006580352783203125f), float3(-0.7983000278472900390625f, 0.032999999821186065673828125f, 0.57539999485015869140625f), float3(0.111000001430511474609375f, -0.110500000417232513427734375f, 0.105999998748302459716796875f), float3(-0.01219999976456165313720703125f, 0.2632000148296356201171875f, 0.167699992656707763671875f), float3(-0.2558000087738037109375f, -0.3066000044345855712890625f, 0.2387000024318695068359375f), float3(0.55379998683929443359375f, 0.074500001966953277587890625f, 0.313600003719329833984375f), float3(-0.6068999767303466796875f, 0.4221999943256378173828125f, 0.388999998569488525390625f), float3(0.02539999969303607940673828125f, -0.11280000209808349609375f, 0.0568999983370304107666015625f), float3(0.099699996411800384521484375f, 0.17389999330043792724609375f, 0.092299997806549072265625f), float3(-0.3093999922275543212890625f, -0.09870000183582305908203125f, 0.139400005340576171875f), float3(0.4327000081539154052734375f, -0.1999000012874603271484375f, 0.1902000010013580322265625f), float3(-0.25150001049041748046875f, 0.600899994373321533203125f, 0.24089999496936798095703125f), float3(-0.2863999903202056884765625f, -0.796199977397918701171875f, 0.2888999879360198974609375f), float3(0.1259000003337860107421875f, 0.06620000302791595458984375f, 0.0445999987423419952392578125f), float3(-0.23729999363422393798828125f, 0.06260000169277191162109375f, 0.0703999996185302734375f), float3(0.20759999752044677734375f, -0.3228000104427337646484375f, 0.099899999797344207763671875f), float3(0.092799998819828033447265625f, 0.54030001163482666015625f, 0.1283999979496002197265625f), float3(-0.58029997348785400390625f, -0.449400007724761962890625f, 0.1532000005245208740234375f), float3(0.93529999256134033203125f, -0.07750000059604644775390625f, 0.17229999601840972900390625f), float3(-0.11720000207424163818359375f, 0.12669999897480010986328125f, 0.02740000002086162567138671875f), float3(0.0013999999500811100006103515625f, -0.2901000082492828369140625f, 0.0390000008046627044677734375f), float3(0.2951000034809112548828125f, 0.3253000080585479736328125f, 0.0483000017702579498291015625f), float3(-0.609600007534027099609375f, -0.0564999990165233612060546875f, 0.0526000000536441802978515625f), float3(0.641200006008148193359375f, -0.486699998378753662109375f, 0.0498999990522861480712890625f) };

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

Texture2D<float4> closedKeyMap : register(t0, space2);
SamplerState _closedKeyMap_sampler : register(s0, space2);
Texture2D<float4> liftMap : register(t1, space2);
SamplerState _liftMap_sampler : register(s1, space2);
Texture2D<float4> simMaskMap : register(t2, space2);
SamplerState _simMaskMap_sampler : register(s2, space2);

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

float depthAt(float2 at, int2 limitPx)
{
    float2 key = closedKeyMap.Load(int3(clamp(int2(floor(at)), int2(0, 0), limitPx), 0)).zw;
    float _87;
    if (key.x > (-9000.0f))
    {
        _87 = (key.x + key.y) * 27.7128124237060546875f;
    }
    else
    {
        _87 = -100000.0f;
    }
    return _87;
}

float2 slope(float centre, float before, float after, float before2, float after2, float span)
{
    float back = centre - before;
    float ahead = after - centre;
    float bump = min(back, -ahead);
    if (abs(back - ahead) < 1.2000000476837158203125f)
    {
        return float2((0.5f * (back + ahead)) / span, bump);
    }
    float backBend = abs(back - (before - before2));
    float aheadBend = abs(ahead - (after2 - after));
    return float2(((backBend < aheadBend) ? back : ahead) / span, bump);
}

void frag_main()
{
    float _166;
    if (ambient_extent.w > 0.5f)
    {
        _166 = ambient_extent.w;
    }
    else
    {
        _166 = 1.0f;
    }
    float ambScale = _166;
    float2 param = floor(gl_FragCoord.xy);
    float param_1 = ambScale;
    float2 rawPx = termPixel(param, param_1);
    color = 1.0f.xxxx;
    bool _193 = rawPx.x >= (ambient_extent.x + ambScale);
    bool _204;
    if (!_193)
    {
        _204 = rawPx.y >= (ambient_extent.y + ambScale);
    }
    else
    {
        _204 = _193;
    }
    bool _213;
    if (!_204)
    {
        _213 = ambient_params.y <= 0.001000000047497451305389404296875f;
    }
    else
    {
        _213 = _204;
    }
    bool _222;
    if (!_213)
    {
        _222 = ambient_sunLot.w <= 0.0f;
    }
    else
    {
        _222 = _213;
    }
    if (_222)
    {
        return;
    }
    int2 limitPx = max((int2(ambient_extent.xy) - int2(1, 1)), int2(0, 0));
    int2 fullPx = clamp(int2(floor(rawPx)), int2(0, 0), limitPx);
    float2 closedKey = closedKeyMap.Load(int3(fullPx, 0)).xy;
    if (closedKey.x <= (-9000.0f))
    {
        return;
    }
    float snowCap = 0.0f;
    uint _256_dummy_parameter;
    if (int2(spvTextureSize(liftMap, uint(0), _256_dummy_parameter)).x > 1)
    {
        float4 lift = liftMap.Load(int3(fullPx, 0));
        bool _270 = lift.z > 0.5f;
        bool _278;
        if (!_270)
        {
            _278 = lift.w >= 0.9900000095367431640625f;
        }
        else
        {
            _278 = _270;
        }
        if (_278)
        {
            return;
        }
        if (lift.z < (-0.00200000009499490261077880859375f))
        {
            snowCap = clamp(-lift.z, 0.0f, 1.0f);
        }
    }
    float2 pixel = float2(fullPx) + 0.5f.xx;
    uint _300_dummy_parameter;
    bool _302 = int2(spvTextureSize(simMaskMap, uint(0), _300_dummy_parameter)).x > 1;
    bool _315;
    if (_302)
    {
        _315 = simMaskMap.Sample(_simMaskMap_sampler, pixel / ambient_extent.xy).x > 0.449999988079071044921875f;
    }
    else
    {
        _315 = _302;
    }
    if (_315)
    {
        return;
    }
    float scale = max(ambient_view.z, 0.25f);
    float span = 4.5f;
    float spanPx = span * scale;
    float z = (closedKey.x + closedKey.y) * 27.7128124237060546875f;
    float2 param_2 = pixel - float2(spanPx, 0.0f);
    int2 param_3 = limitPx;
    float2 param_4 = pixel + float2(spanPx, 0.0f);
    int2 param_5 = limitPx;
    float2 param_6 = pixel - float2(2.0f * spanPx, 0.0f);
    int2 param_7 = limitPx;
    float2 param_8 = pixel + float2(2.0f * spanPx, 0.0f);
    int2 param_9 = limitPx;
    float param_10 = z;
    float param_11 = depthAt(param_2, param_3);
    float param_12 = depthAt(param_4, param_5);
    float param_13 = depthAt(param_6, param_7);
    float param_14 = depthAt(param_8, param_9);
    float param_15 = span;
    float2 acrossX = slope(param_10, param_11, param_12, param_13, param_14, param_15);
    float2 param_16 = pixel - float2(0.0f, spanPx);
    int2 param_17 = limitPx;
    float2 param_18 = pixel + float2(0.0f, spanPx);
    int2 param_19 = limitPx;
    float2 param_20 = pixel - float2(0.0f, 2.0f * spanPx);
    int2 param_21 = limitPx;
    float2 param_22 = pixel + float2(0.0f, 2.0f * spanPx);
    int2 param_23 = limitPx;
    float param_24 = z;
    float param_25 = depthAt(param_16, param_17);
    float param_26 = depthAt(param_18, param_19);
    float param_27 = depthAt(param_20, param_21);
    float param_28 = depthAt(param_22, param_23);
    float param_29 = span;
    float2 acrossY = slope(param_24, param_25, param_26, param_27, param_28, param_29);
    float solid = 1.0f - smoothstep(1.0f, 5.0f, max(acrossX.y, acrossY.y));
    float2 tilt = clamp(float2(acrossX.x, acrossY.x), (-4.0f).xx, 4.0f.xx) * solid;
    float3 normal = normalize(float3(-tilt, 1.0f));
    float3 lifted = float3(0.0f, 0.0f, z) + (normal * 2.599999904632568359375f);
    int2 cell = int2(mod(floor((pixel - ambient_view.xy) / ambScale.xx), 4.0f.xx));
    int order = cell.x + (4 * cell.y);
    float turn = (float((order * 7) & 15) + 0.5f) / 16.0f;
    float stride = (float(((order * 11) + 5) & 15) + 0.5f) / 16.0f;
    float reach = 30.0f * lerp(0.693333327770233154296875f, 0.996666729450225830078125f, stride);
    float spin = turn * 6.283185482025146484375f;
    float k = 1.0f / (1.0f + normal.z);
    float3 t0 = float3(1.0f - ((normal.x * normal.x) * k), ((-normal.x) * normal.y) * k, -normal.x);
    float3 b0 = float3(((-normal.x) * normal.y) * k, 1.0f - ((normal.y * normal.y) * k), -normal.y);
    float3 tangent = (t0 * cos(spin)) + (b0 * sin(spin));
    float3 bitangent = (b0 * cos(spin)) - (t0 * sin(spin));
    float hits = 0.0f;
    for (int i = 0; i < 40; i++)
    {
        float3 tap = _755[i] * reach;
        float3 at = ((lifted + (tangent * tap.x)) + (bitangent * tap.y)) + (normal * tap.z);
        float2 param_30 = pixel + (at.xy * scale);
        int2 param_31 = limitPx;
        float over = depthAt(param_30, param_31) - at.z;
        hits += (smoothstep(0.0f, 2.0f, over) * smoothstep(0.0f, 1.0f, 14.0f / max(over, 0.001000000047497451305389404296875f)));
    }
    float occ = (clamp((hits / 40.0f) * 1.5750000476837158203125f, 0.0f, 0.85000002384185791015625f) * (1.0f - snowCap)) * lerp(0.300000011920928955078125f, 1.0f, solid);
    color = float4(1.0f - occ, 0.0f, 0.0f, 1.0f);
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
