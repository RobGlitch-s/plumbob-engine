Texture2D<float4> Texture0 : register(t0, space2);
Texture2D<float4> Texture1 : register(t1, space2);
Texture2D<float4> Texture2 : register(t2, space2);
SamplerState Sampler0 : register(s0, space2);
SamplerState Sampler1 : register(s1, space2);
SamplerState Sampler2 : register(s2, space2);

float4 main(float marker : TEXCOORD0) : SV_Target0
{
    float2 uv = float2(1.25, 0.5);
    return float4(
        Texture0.SampleLevel(Sampler0, uv, 0).r,
        Texture1.SampleLevel(Sampler1, uv, 0).r,
        Texture2.SampleLevel(Sampler2, uv, 0).r,
        marker);
}
