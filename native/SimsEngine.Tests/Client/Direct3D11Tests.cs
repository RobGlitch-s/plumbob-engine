using SimsSDL;
using SimsSDL.Interop;

namespace SimsEngine.Tests.Client;

public sealed class Direct3D11Tests
{
    [Theory]
    [InlineData(true, null, null, "direct3d12,vulkan,direct3d11")]
    [InlineData(false, null, null, "vulkan,direct3d11")]
    [InlineData(true, "vulkan", null, "vulkan,direct3d12,direct3d11")]
    [InlineData(true, "direct3d11", null, "direct3d11,direct3d12,vulkan")]
    [InlineData(true, "direct3d11", "direct3d11", "direct3d12,vulkan")]
    [InlineData(true, null, "direct3d12", "vulkan,direct3d11")]
    [InlineData(true, "vulkan", "vulkan", "direct3d11,direct3d12")]
    [InlineData(false, "direct3d12", "unknown", "vulkan,direct3d11")]
    public void RecoverySkipsInterruptedDriverAndKeepsAlternatives(bool dxil, string? saved, string? interrupted, string order)
    {
        Assert.Equal(order.Split(','), GPUContext.WindowsDriverOrder(dxil, saved, interrupted));
    }

    [Fact]
    public void ShaderModel5PreservesBindingsAndLimitsLoopHintsToSeasonalKernels()
    {
        const string input = "register(t15, space2) register(s15, space2) register(b0, space3) for (";
        Assert.Equal("register(t15) register(s15) register(b0) for (", DxbcCompiler.ShaderModel5("ambient.frag", input));
        Assert.Equal("register(t15) register(s15) register(b0) [loop] for (", DxbcCompiler.ShaderModel5("seasonWinter.frag", input));
    }

    [Fact]
    public void WindowsCompilesValidShaderModel5Bytecode()
    {
        if (!OperatingSystem.IsWindows()) return;
        string path = Path.GetTempFileName();
        try
        {
            DxbcCompiler.Compile("pixel.frag", "float4 main() : SV_Target { return float4(1,0,0,1); }", path);
            byte[] data = File.ReadAllBytes(path);
            Assert.True(data.AsSpan().StartsWith("DXBC"u8));
            Assert.True(data.AsSpan().IndexOf("SHEX"u8) > 0);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
