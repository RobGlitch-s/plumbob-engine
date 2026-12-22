using System.Text.RegularExpressions;

namespace SimsSDL.Interop;

internal static unsafe partial class DxbcCompiler
{
    [LibraryImport("d3dcompiler_47.dll", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int D3DCompile(byte* source, nuint length, string name, nint macros, nint include,
        string entry, string profile, uint flags, uint effects, out nint code, out nint errors);

    private static ReadOnlySpan<byte> Bytes(nint blob)
    {
        var table = *(nint**)blob;
        var data = (delegate* unmanaged[Stdcall]<nint, byte*>)table[3];
        var size = (delegate* unmanaged[Stdcall]<nint, nuint>)table[4];
        return new ReadOnlySpan<byte>(data(blob), checked((int)size(blob)));
    }

    internal static string ShaderModel5(string name, string hlsl)
    {
        string source = Regex.Replace(hlsl, @"register\(([bstu]\d+),\s*space\d+\)", "register($1)");
        // FXC's automatic unrolling of the seasonal kernels consumes several GB per shader.
        return name is "seasonAutumn.frag" or "seasonWinter.frag"
            ? source.Replace("for (", "[loop] for (", StringComparison.Ordinal)
            : source;
    }

    internal static void Compile(string name, string hlsl, string output)
    {
        string profile = name.EndsWith(".vert", StringComparison.Ordinal) ? "vs_5_0" : "ps_5_0";
        byte[] source = Encoding.UTF8.GetBytes(ShaderModel5(name, hlsl));
        fixed (byte* ptr = source)
        {
            int hr = D3DCompile(ptr, (nuint)source.Length, name, 0, 0, "main", profile, 0, 0, out nint code, out nint errors);
            try
            {
                if (hr < 0)
                {
                    string reason = errors == 0 ? $"0x{hr:X8}" : Encoding.UTF8.GetString(Bytes(errors)).TrimEnd('\0');
                    throw new ContentError($"Direct3D 11 shader {name} failed to compile: {reason}");
                }
                File.WriteAllBytes(output, Bytes(code));
            }
            finally
            {
                if (code != 0) Marshal.Release(code);
                if (errors != 0) Marshal.Release(errors);
            }
        }
    }

    internal static int CompileDirectory(string input, string output)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(input, "*.hlsl"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                Compile(name, File.ReadAllText(file), Path.Combine(output, name + ".dxbc"));
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
