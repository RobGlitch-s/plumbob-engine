ByteAddressBuffer Constants : register(t0, space0);

struct Output
{
    float Marker : TEXCOORD0;
    float4 Position : SV_Position;
};

Output main(uint id : SV_VertexID)
{
    Output output;
    output.Marker = asfloat(Constants.Load(0));
    output.Position = float4(id == 1 ? 3 : -1, id == 2 ? 3 : -1, 0, 1);
    return output;
}
