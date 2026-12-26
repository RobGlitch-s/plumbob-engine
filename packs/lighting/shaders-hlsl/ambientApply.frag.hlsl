static const float2 _1003[10] = { float2(1.0f, 0.0f), 0.7070000171661376953125f.xx, float2(0.0f, 1.0f), float2(-0.7070000171661376953125f, 0.7070000171661376953125f), float2(1.93200004100799560546875f, 0.51800000667572021484375f), 1.414000034332275390625f.xx, float2(0.51800000667572021484375f, 1.93200004100799560546875f), float2(-0.51800000667572021484375f, 1.93200004100799560546875f), float2(-1.414000034332275390625f, 1.414000034332275390625f), float2(-1.93200004100799560546875f, 0.51800000667572021484375f) };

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

Texture2D<float4> depthMap : register(t1, space2);
SamplerState _depthMap_sampler : register(s1, space2);
Texture2D<float4> sceneColorMap : register(t2, space2);
SamplerState _sceneColorMap_sampler : register(s2, space2);
Texture2D<float4> lightMap : register(t0, space2);
SamplerState _lightMap_sampler : register(s0, space2);
Texture2D<float4> sunShadowMap : register(t3, space2);
SamplerState _sunShadowMap_sampler : register(s3, space2);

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

float3 groundLight(int2 pixel, float4 center)
{
    float spacing = max(1.0f, ambient_view.z * 2.099999904632568359375f);
    uint _967_dummy_parameter;
    int2 limit = int2(spvTextureSize(lightMap, uint(0), _967_dummy_parameter)) - int2(1, 1);
    float3 sum = center.xyz;
    float weight = 1.0f;
    for (int i = 0; i < 10; i++)
    {
        int2 offset = int2(round(_1003[i] * spacing));
        float w = (i < 4) ? 0.680000007152557373046875f : 0.2599999904632568359375f;
        float4 a = lightMap.Load(int3(clamp(pixel - offset, int2(0, 0), limit), 0));
        float4 b = lightMap.Load(int3(clamp(pixel + offset, int2(0, 0), limit), 0));
        if (a.w == center.w)
        {
            sum += (a.xyz * w);
            weight += w;
        }
        if (b.w == center.w)
        {
            sum += (b.xyz * w);
            weight += w;
        }
    }
    return sum / weight.xxx;
}

float4 fringeLight(int2 pixel, int2 axis, float depth, float3 here, float3 light)
{
    int2 limit = int2(ambient_extent.xy) - int2(1, 1);
    int reach = clamp(int(ceil(ambient_view.z * 0.75f)), 1, 4);
    int2 stepPx = axis * reach.xx;
    int2 a = max((pixel - stepPx), int2(0, 0));
    int2 b = min((pixel + stepPx), limit);
    float da = depthMap.Load(int3(a, 0)).x;
    float db = depthMap.Load(int3(b, 0)).x;
    if ((depth - min(da, db)) < 0.000600000028498470783233642578125f)
    {
        return 0.0f.xxxx;
    }
    bool2 _530 = (da < db).xx;
    int2 front = int2(_530.x ? a.x : b.x, _530.y ? a.y : b.y);
    bool2 _538 = (da < db).xx;
    int2 back = int2(_538.x ? b.x : a.x, _538.y ? b.y : a.y);
    float3 frontLight = lightMap.Load(int3(front, 0)).xyz;
    float ratio = dot(frontLight, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)) / max(dot(light, float3(0.2125999927520751953125f, 0.715200006961822509765625f, 0.072200000286102294921875f)), 9.9999997473787516355514526367188e-05f);
    if (ratio >= 0.85000002384185791015625f)
    {
        return 0.0f.xxxx;
    }
    float confidence = 1.0f - smoothstep(0.550000011920928955078125f, 0.85000002384185791015625f, ratio);
    if ((depth - max(da, db)) >= 0.000600000028498470783233642578125f)
    {
        float3 bound = max(frontLight, lightMap.Load(int3(back, 0)).xyz);
        return float4(min(bound - light, 0.0f.xxx) * confidence, confidence);
    }
    float3 background = sceneColorMap.Load(int3(back, 0)).xyz;
    float3 foreground = sceneColorMap.Load(int3(front, 0)).xyz;
    float3 span = foreground - background;
    float contrast = dot(span, span);
    float coverage = clamp(dot(here - background, span) / max(contrast, 9.9999997473787516355514526367188e-06f), 0.0f, 1.0f);
    float3 error = here - lerp(background, foreground, coverage.xxx);
    confidence *= ((1.0f - smoothstep(0.014999999664723873138427734375f, 0.100000001490116119384765625f, dot(error, error) / max(contrast, 9.9999997473787516355514526367188e-06f))) * smoothstep(0.0199999995529651641845703125f, 0.1500000059604644775390625f, coverage));
    float3 estimate = lerp(background, foreground, coverage.xxx);
    float3 share = (foreground * coverage) / max(estimate, 0.001000000047497451305389404296875f.xxx);
    float3 resolved = lerp(light, frontLight, share);
    float3 litFront = foreground * frontLight;
    float3 litBack = background * light;
    float3 bounded = clamp(resolved * here, min(litFront, litBack), max(litFront, litBack));
    float3 correction = (bounded / max(here, 0.001000000047497451305389404296875f.xxx)) - light;
    return float4(min(correction, 0.0f.xxx) * confidence, confidence);
}

float4 edgeLightDelta(int2 pixel, int2 axis, float depth, float3 here, float3 light)
{
    int2 limit = int2(ambient_extent.xy) - int2(1, 1);
    int2 a = max((pixel - axis), int2(0, 0));
    int2 b = min((pixel + axis), limit);
    float da = abs(depthMap.Load(int3(a, 0)).x - depth);
    float db = abs(depthMap.Load(int3(b, 0)).x - depth);
    bool _325 = max(da, db) < 0.000600000028498470783233642578125f;
    bool _333;
    if (!_325)
    {
        _333 = min(da, db) >= 0.000600000028498470783233642578125f;
    }
    else
    {
        _333 = _325;
    }
    if (_333)
    {
        return 0.0f.xxxx;
    }
    bool2 _345 = (da > db).xx;
    int2 other = int2(_345.x ? a.x : b.x, _345.y ? a.y : b.y);
    bool2 _355 = (da > db).xx;
    float3 sameColor = sceneColorMap.Load(int3(int2(_355.x ? b.x : a.x, _355.y ? b.y : a.y), 0)).xyz;
    float3 otherColor = sceneColorMap.Load(int3(other, 0)).xyz;
    float3 span = otherColor - sameColor;
    float contrast = dot(span, span);
    float energy = dot(sameColor, sameColor) + dot(otherColor, otherColor);
    float separation = contrast / max(energy, 0.001000000047497451305389404296875f);
    if (separation <= 0.25f)
    {
        return 0.0f.xxxx;
    }
    float coverage = dot(here - sameColor, span) / contrast;
    if ((coverage <= 0.0f) || (coverage >= 0.60000002384185791015625f))
    {
        return 0.0f.xxxx;
    }
    float3 estimate = sameColor + (span * coverage);
    float3 error = here - estimate;
    float residual = dot(error, error) / contrast;
    float confidence = ((smoothstep(0.25f, 0.5f, separation) * (1.0f - smoothstep(0.001000000047497451305389404296875f, 0.00999999977648258209228515625f, residual))) * smoothstep(0.0f, 0.125f, coverage)) * (1.0f - smoothstep(0.5f, 0.60000002384185791015625f, coverage));
    float3 otherLight = lightMap.Load(int3(other, 0)).xyz;
    float3 share = (otherColor * coverage) / max(estimate, 0.001000000047497451305389404296875f.xxx);
    return float4(((otherLight - light) * share) * confidence, confidence);
}

float3 edgeBlendedLight(int2 pixel, float3 light)
{
    float depth = depthMap.Load(int3(pixel, 0)).x;
    float3 here = sceneColorMap.Load(int3(pixel, 0)).xyz;
    int2 param = pixel;
    int2 param_1 = int2(1, 0);
    float param_2 = depth;
    float3 param_3 = here;
    float3 param_4 = light;
    float4 fx = fringeLight(param, param_1, param_2, param_3, param_4);
    int2 param_5 = pixel;
    int2 param_6 = int2(0, 1);
    float param_7 = depth;
    float3 param_8 = here;
    float3 param_9 = light;
    float4 fy = fringeLight(param_5, param_6, param_7, param_8, param_9);
    if (max(fx.w, fy.w) > 0.0f)
    {
        float3 _757;
        if (fx.w > fy.w)
        {
            _757 = fx.xyz;
        }
        else
        {
            _757 = fy.xyz;
        }
        return light + _757;
    }
    int2 param_10 = pixel;
    int2 param_11 = int2(1, 0);
    float param_12 = depth;
    float3 param_13 = here;
    float3 param_14 = light;
    float4 x = edgeLightDelta(param_10, param_11, param_12, param_13, param_14);
    int2 param_15 = pixel;
    int2 param_16 = int2(0, 1);
    float param_17 = depth;
    float3 param_18 = here;
    float3 param_19 = light;
    float4 y = edgeLightDelta(param_15, param_16, param_17, param_18, param_19);
    return light + ((x.xyz + y.xyz) / max(x.w + y.w, 1.0f).xxx);
}

float shaftStrength()
{
    return (((((1.12000000476837158203125f * ambient_clouds.y) * smoothstep(0.100000001490116119384765625f, 0.449999988079071044921875f, ambient_contact.z)) * (1.0f - smoothstep(0.25f, 0.85000002384185791015625f, ambient_clouds.x))) * (1.0f - smoothstep(0.0500000007450580596923828125f, 0.5f, ambient_weather.x))) * (1.0f - smoothstep(0.25f, 0.819999992847442626953125f, ambient_weather.w))) * smoothstep(0.3499999940395355224609375f, 0.85000002384185791015625f, ambient_view.z);
}

float hash12(float2 q)
{
    float3 r = frac(q.xyx * 0.103100001811981201171875f);
    r += dot(r, r.yzx + 33.3300018310546875f.xxx).xxx;
    return frac((r.x + r.y) * r.z);
}

float2 termShift(float s)
{
    return mod(floor(ambient_view.xy + 0.5f.xx), s.xx);
}

float2 shadowProjection()
{
    float2 slope = ambient_sunLot.xy / max(ambient_sunLot.z, 0.180000007152557373046875f).xx;
    return float2(32.0f * (slope.x - slope.y), (16.0f * (slope.x + slope.y)) - 40.0f) * (ambient_view.z / ambient_extent.w);
}

float dust(float2 pixel)
{
    float strength = shaftStrength();
    bool _810 = strength < 0.00999999977648258209228515625f;
    bool _817;
    if (!_810)
    {
        _817 = ambient_view.z < 0.85000002384185791015625f;
    }
    else
    {
        _817 = _810;
    }
    if (_817)
    {
        return 0.0f;
    }
    float2 scene = (pixel - ambient_view.xy) / ambient_view.z.xx;
    float2 p = (scene - (float2(1.35000002384185791015625f, -1.89999997615814208984375f) * ambient_weather.z)) / 11.0f.xx;
    float2 cell = floor(p);
    float2 param = cell;
    float seed = hash12(param);
    float2 param_1 = cell + 71.0f.xx;
    float2 d = (frac(p) - 0.25f.xx) - (float2(seed, hash12(param_1)) * 0.5f);
    float r2 = dot(d, d);
    bool _871 = r2 > 0.004999999888241291046142578125f;
    bool _882;
    if (!_871)
    {
        _882 = depthMap.Load(int3(int2(pixel), 0)).x < 1.0f;
    }
    else
    {
        _882 = _871;
    }
    if (_882)
    {
        return 0.0f;
    }
    float param_2 = ambient_extent.w;
    float2 pos = (pixel - termShift(param_2)) / ambient_extent.w.xx;
    float2 tap = pos - (shadowProjection() * (0.12999999523162841796875f + (1.35000002384185791015625f * seed)));
    uint _910_dummy_parameter;
    int2 size = int2(spvTextureSize(sunShadowMap, uint(0), _910_dummy_parameter));
    bool _914 = any(bool2(tap.x < 0.0f.xx.x, tap.y < 0.0f.xx.y));
    bool _923;
    if (!_914)
    {
        float2 _920 = float2(size);
        _923 = any(bool2(tap.x >= _920.x, tap.y >= _920.y));
    }
    else
    {
        _923 = _914;
    }
    if (_923)
    {
        return 0.0f;
    }
    float beam = sunShadowMap.Load(int3(int2(tap), 0)).y;
    float pulse = 0.60000002384185791015625f + (0.4000000059604644775390625f * sin((ambient_weather.z * 1.39999997615814208984375f) + (seed * 31.0f)));
    return ((beam * strength) * pulse) * (1.0f - smoothstep(0.0f, 0.004999999888241291046142578125f, r2));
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
    float2 cell = float2(pixel) - floor(ambient_view.xy + 0.5f.xx);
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
    int cls = int(resolved.w + 0.5f);
    bool _1108 = cls > 0;
    bool _1114;
    if (_1108)
    {
        _1114 = ambient_lamp.x > 0.5f;
    }
    else
    {
        _1114 = _1108;
    }
    bool _1120;
    if (_1114)
    {
        _1120 = ambient_lamp.z > 0.001000000047497451305389404296875f;
    }
    else
    {
        _1120 = _1114;
    }
    bool _1126;
    if (_1120)
    {
        _1126 = ambient_extent.z < 0.5f;
    }
    else
    {
        _1126 = _1120;
    }
    if (_1126)
    {
        int2 param = pixel;
        float4 param_1 = resolved;
        float3 _1133 = groundLight(param, param_1);
        resolved.x = _1133.x;
        resolved.y = _1133.y;
        resolved.z = _1133.z;
    }
    int2 param_2 = pixel;
    float3 param_3 = resolved.xyz;
    float3 light = edgeBlendedLight(param_2, param_3);
    if (ambient_clouds.y > 0.5f)
    {
        float2 param_4 = gl_FragCoord.xy;
        light += (float3(0.4799999892711639404296875f, 0.38999998569488525390625f, 0.23999999463558197021484375f) * dust(param_4));
    }
    float3 param_5 = light;
    int2 param_6 = pixel;
    int param_7 = cls;
    float3 _1169 = ditherOut(param_5, param_6, param_7);
    color = float4(_1169, 1.0f);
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
