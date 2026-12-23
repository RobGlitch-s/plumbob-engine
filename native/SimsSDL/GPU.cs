using System.Collections.Concurrent;
using System.Numerics;

namespace SimsSDL;

public sealed class SDLError : Exception
{
    public SDLError(string context) : this(context, SDL_GetError()) { }

    internal SDLError(string context, string detail)
        : base($"{context}: {detail}")
    {
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct Quad
{
    public Vector4 Rect;
    public Vector4 CanvasPadding;
    public Vector4 UvRect;
    public Vector4 DepthInterval;
    public Vector4 Tint;

    public Quad()
    {
        Rect = Vector4.Zero;
        CanvasPadding = Vector4.Zero;
        UvRect = new Vector4(0f, 0f, 1f, 1f);
        DepthInterval = Vector4.Zero;
        Tint = Vector4.One;
    }

    public Quad(Vector4 rect, Vector2 canvas, bool flip = false, float opacity = 1f)
    {
        Rect = rect;
        CanvasPadding = new Vector4(canvas.X, canvas.Y, flip ? 1f : 0f, opacity);
        UvRect = new Vector4(0f, 0f, 1f, 1f);
        DepthInterval = Vector4.Zero;
        Tint = Vector4.One;
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct TerrainVertex
{
    public Vector2 Position;

    // x: grass blade/wear state [0..1] (terrain.frag); y: ground depth (groundDepth.vert).
    public Vector2 Grass;

    // Normalized sRGB Color/Dark ramp endpoints interpolated in sRGB before toLinear in terrain.frag.
    public Vector4 Color;
    public Vector4 Dark;

    public TerrainVertex()
    {
        Position = Vector2.Zero;
        Grass = Vector2.Zero;
        Color = Vector4.Zero;
        Dark = Vector4.Zero;
    }

    public TerrainVertex(Vector2 position, Vector2 grass, Vector4 color, Vector4 dark)
    {
        Position = position;
        Grass = grass;
        Color = color;
        Dark = dark;
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct AvatarVertex
{
    public Vector4 Position;
    public Vector2 Uv;
    public Vector2 Padding;
    public Vector4 Normal;

    public AvatarVertex()
    {
        Position = Vector4.Zero;
        Uv = Vector2.Zero;
        Padding = Vector2.Zero;
        Normal = Vector4.Zero;
    }

    public AvatarVertex(Vector4 position, Vector2 uv, Vector4 normal)
    {
        Position = position;
        Uv = uv;
        Padding = Vector2.Zero;
        Normal = normal;
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct SpriteBatchVertex
{
    public Vector4 Rect;
    public Vector4 UvRect;
    public Vector4 Tint;
    public Vector4 Params;

    public SpriteBatchVertex(Vector4 rect, Vector4 uvRect, Vector4 tint, float flip, float opacity, float uiThreshold, float antiAlias)
    {
        Rect = rect;
        UvRect = uvRect;
        Tint = tint;
        Params = new Vector4(flip, opacity, uiThreshold, antiAlias);
    }
}

// Refcounted so child textures/buffers finalize before SDL_DestroyGPUDevice regardless of GC finalizer order.
public sealed class GPUDevice : IDisposable
{
    private nint _handle;
    private int _refs;
    private int _ownerReleased;

    public nint Handle => Volatile.Read(ref _handle);

    public GPUDevice(nint handle)
    {
        if (handle == nint.Zero)
            throw new ArgumentException("GPU device handle cannot be zero.", nameof(handle));
        _handle = handle;
        _refs = 1;
    }

    internal bool Retain()
    {
        while (true)
        {
            int current = Volatile.Read(ref _refs);
            if (current <= 0)
                return false;
            if (Interlocked.CompareExchange(ref _refs, current + 1, current) == current)
                return true;
        }
    }

    internal void ReleaseRef()
    {
        if (Interlocked.Decrement(ref _refs) == 0)
        {
            nint handle = Interlocked.Exchange(ref _handle, nint.Zero);
            if (handle != nint.Zero)
                SDL_DestroyGPUDevice(handle);
        }
    }

    private void ReleaseOwnerRef()
    {
        if (Interlocked.Exchange(ref _ownerReleased, 1) == 0)
            ReleaseRef();
    }

    public void Dispose()
    {
        ReleaseOwnerRef();
        GC.SuppressFinalize(this);
    }

    ~GPUDevice() => ReleaseOwnerRef();
}

public sealed class GPUTexture : IDisposable
{
    private readonly GPUDevice _device;
    private readonly long _byteSize;
    private nint _handle;
    private int _disposed;
    private int _refs = 1;
    private Action<GPUTexture>? _onZeroRefs;

    public nint Handle => Volatile.Read(ref _handle);
    public int Width { get; }
    public int Height { get; }
    public uint Format { get; }
    public uint NumLevels { get; }
    public int SampleCount { get; }

    public GPUTexture(
        nint handle,
        int width,
        int height,
        uint format,
        GPUDevice device,
        long byteSize = -1,
        uint numLevels = 1,
        int sampleCount = SDL_GPU_SAMPLECOUNT_1)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (handle == nint.Zero)
            throw new ArgumentException("GPU texture handle cannot be zero.", nameof(handle));
        if (!device.Retain())
            throw new ObjectDisposedException(nameof(GPUDevice));
        _handle = handle;
        Width = width;
        Height = height;
        Format = format;
        NumLevels = Math.Max(1u, numLevels);
        SampleCount = sampleCount;
        _device = device;
        _byteSize = byteSize >= 0 ? byteSize : EstimateByteSize(width, height, format, NumLevels, sampleCount);
        if (_byteSize > 0)
            GC.AddMemoryPressure(_byteSize);
    }

    private static long EstimateByteSize(int width, int height, uint format, uint numLevels, int sampleCount)
    {
        long baseBytes = (long)Math.Max(1, width) * Math.Max(1, height) * format switch
        {
            SDL_GPU_TEXTUREFORMAT_R8_UNORM => 1L,
            SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT => 8L,
            _ => 4L,
        };
        long samples = sampleCount switch
        {
            SDL_GPU_SAMPLECOUNT_2 => 2L,
            SDL_GPU_SAMPLECOUNT_4 => 4L,
            _ => 1L,
        };
        long scaled = baseBytes * samples;
        return numLevels > 1 ? scaled * 4L / 3L : scaled;
    }

    private void ReleaseNative()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        nint handle = Interlocked.Exchange(ref _handle, nint.Zero);
        if (handle != nint.Zero)
        {
            nint dev = _device.Handle;
            if (dev != nint.Zero)
                SDL_ReleaseGPUTexture(dev, handle);
        }
        if (_byteSize > 0)
            GC.RemoveMemoryPressure(_byteSize);
        _device.ReleaseRef();
    }

    internal bool TryRetain()
    {
        while (true)
        {
            int current = Volatile.Read(ref _refs);
            if (current <= 0 || Volatile.Read(ref _disposed) != 0)
                return false;
            if (Interlocked.CompareExchange(ref _refs, current + 1, current) == current)
                return true;
        }
    }

    internal void SetZeroRefCallback(Action<GPUTexture> callback)
    {
        _onZeroRefs = callback;
    }

    public void Dispose()
    {
        if (Interlocked.Decrement(ref _refs) == 0)
        {
            _onZeroRefs?.Invoke(this);
            ReleaseNative();
            GC.SuppressFinalize(this);
        }
    }

    ~GPUTexture() => ReleaseNative();
}

public sealed class GPUBuffer : IDisposable
{
    private readonly GPUDevice _device;
    private readonly long _byteSize;
    private nint _handle;
    private int _disposed;

    public nint Handle => Volatile.Read(ref _handle);
    public int Count { get; }
    public long ByteSize => _byteSize;

    public GPUBuffer(nint handle, int count, GPUDevice device, long byteSize = 0)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (handle == nint.Zero)
            throw new ArgumentException("GPU buffer handle cannot be zero.", nameof(handle));
        if (!device.Retain())
            throw new ObjectDisposedException(nameof(GPUDevice));
        _handle = handle;
        Count = count;
        _device = device;
        _byteSize = byteSize > 0 ? byteSize : Math.Max(0L, count);
        if (_byteSize > 0)
            GC.AddMemoryPressure(_byteSize);
    }

    private void ReleaseNative()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        nint handle = Interlocked.Exchange(ref _handle, nint.Zero);
        if (handle != nint.Zero)
        {
            nint dev = _device.Handle;
            if (dev != nint.Zero)
                SDL_ReleaseGPUBuffer(dev, handle);
        }
        if (_byteSize > 0)
            GC.RemoveMemoryPressure(_byteSize);
        _device.ReleaseRef();
    }

    public void Dispose()
    {
        ReleaseNative();
        GC.SuppressFinalize(this);
    }

    ~GPUBuffer() => ReleaseNative();
}

public sealed class GPUContext : IDisposable
{
    public enum DepthMode
    {
        Flat,
        Mesh,
        MeshEdge,
        MeshDepthPrepass,
        MeshDepthBack,
        MeshEqual,
        DepthReset,
    }

    public enum Program
    {
        Sprite,
        SpriteBatch,
        SpriteDepthBatch,
        Ghost,
        SpriteDepth,
        Terrain,
        Placement,
        Surface,
        Avatar,
        GroundDepth,
        HeightScatter,
        AvatarMask,
        Censor,
        SurfaceInfoSprite,
        SurfaceInfoMesh,
        FloorDepth,
        SpriteDepthAtlas,
    }

    public const uint ColorFormat = SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM_SRGB;

    public const uint LiftFormat = SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT;

    public const uint DepthFormat = SDL_GPU_TEXTUREFORMAT_D32_FLOAT;

    public const uint MaskFormat = SDL_GPU_TEXTUREFORMAT_R8_UNORM;

    public const uint SurfaceInfoFormat = SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM;

    public readonly record struct SharedTextureKey(int Width, int Height, bool Depth8, bool Mipmapped, ulong Hash1, ulong Hash2);

    internal readonly record struct ShaderSpec(string Name, int Stage, uint Samplers = 0, uint StorageBuffers = 0, uint Uniforms = 0);

    private readonly record struct PipelineKey(Program Program, DepthMode Depth, int SampleCount, string FragmentOverride);
    private readonly record struct PluginPipelineKey(string FragmentSource, uint TargetFormat, SimsNative.Plugins.PluginBlendMode BlendMode, uint SecondaryFormat);

    private GPUDevice _owner = null!;
    private readonly Dictionary<string, nint> _shaders = new(StringComparer.Ordinal);
    private readonly Dictionary<PipelineKey, nint> _pipelines = new();
    private readonly Dictionary<PipelineKey, (nint Vertex, nint Fragment)> _pipelineShaderHandles = new();
    private readonly Dictionary<PluginPipelineKey, nint> _pluginPipelines = new();
    private readonly Dictionary<PluginPipelineKey, (nint Vertex, nint Fragment)> _pluginPipelineShaderHandles = new();
    private readonly Dictionary<(string Fragment, int SampleCount), nint> _depthCopyPipelines = new();
    private readonly Dictionary<string, string> _hotCoreShaders = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _hotEffectShaders = new(StringComparer.Ordinal);
    private readonly HashSet<string> _activePluginShaders = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _shaderAssetSupport = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _shaderFileNames = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<SharedTextureKey, GPUTexture> _sharedTextures = new();
    private readonly string? _pipelineListPath;
    private readonly string? _recoveryPath;
    private readonly string _activeDriver = "unknown";
    private SDLError? _runtimeFailure;
    private readonly HashSet<string> _usedPipelines = new(StringComparer.Ordinal);
    private string[] _recordedPipelines = [];
    private string[] _prewarmQueue = [];
    private int _prewarmed;
    private nint _batchCommand;
    private nint _batchCopy;
    private int _disposed;

    public static SharedTextureKey ComputeContentKey(int width, int height, bool depth8, bool mipmapped, ReadOnlySpan<byte> pixels)
    {
        ulong h1 = 14695981039346656037UL ^ (uint)pixels.Length;
        ulong h2 = 0x9E3779B97F4A7C15UL ^ ((ulong)(uint)width << 32) ^ (uint)height;
        int i = 0;
        int limit = pixels.Length - 7;
        while (i < limit)
        {
            ulong v = MemoryMarshal.Read<ulong>(pixels.Slice(i, 8));
            h1 = (h1 ^ v) * 1099511628211UL;
            h2 = BitOperations.RotateLeft(h2 ^ (v * 0xBF58476D1CE4E5B9UL), 27) * 0x94D049BB133111EBUL;
            i += 8;
        }
        while (i < pixels.Length)
        {
            byte b = pixels[i++];
            h1 = (h1 ^ b) * 1099511628211UL;
            h2 = BitOperations.RotateLeft(h2 + b, 11) * 0x94D049BB133111EBUL;
        }
        return new SharedTextureKey(width, height, depth8, mipmapped, h1, h2);
    }

    public bool ContainsSharedTexture(SharedTextureKey key) =>
        _sharedTextures.TryGetValue(key, out GPUTexture? existing) && existing.Handle != nint.Zero;

    public GPUTexture? TryAcquireSharedTexture(SharedTextureKey key)
    {
        if (_sharedTextures.TryGetValue(key, out GPUTexture? existing) && existing.TryRetain())
            return existing;
        return null;
    }

    public void RegisterSharedTexture(SharedTextureKey key, GPUTexture texture)
    {
        texture.SetZeroRefCallback(t => _sharedTextures.TryRemove(new KeyValuePair<SharedTextureKey, GPUTexture>(key, t)));
        _sharedTextures[key] = texture;
    }

    public nint Device => _owner.Handle;
    public string DriverName => SDL_GetGPUDeviceDriver(Device);
    public int PreferredSampleCount { get; private set; }
    public nint Sampler { get; private set; }
    public nint RoofSampler { get; private set; }
    public nint AnisoSampler { get; private set; }

    public nint PixelSampler { get; private set; }
    public nint PixelRepeatSampler { get; private set; }

    public IReadOnlyCollection<string> ActivePluginShaders => _activePluginShaders;
    public IReadOnlyDictionary<string, string> HotCoreShaders => _hotCoreShaders;
    public IReadOnlyDictionary<string, string> HotEffectShaders => _hotEffectShaders;
    public bool UsesMetalShaders => (SDL_GetGPUShaderFormats(Device) & SDL_GPU_SHADERFORMAT_MSL) != 0;
    public bool UsesDirect3D11 => IsDirect3D11(Device);
    public bool UsesDirect3D => UsesDirect3D11 || (SDL_GetGPUShaderFormats(Device) & SDL_GPU_SHADERFORMAT_DXIL) != 0;

    internal static string[] WindowsDriverOrder(bool dxil, string? preferred, string? interrupted)
    {
        string[] drivers = dxil ? ["direct3d12", "vulkan", "direct3d11"] : ["vulkan", "direct3d11"];
        int crash = Array.FindIndex(drivers, d => d.Equals(interrupted, StringComparison.OrdinalIgnoreCase));
        if (crash >= 0)
            return [..drivers.Skip(crash + 1), ..drivers.Take(crash)];
        return drivers.OrderByDescending(d => d.Equals(preferred, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    public nint SpriteDepthPipeline => Pipeline(Program.SpriteDepth, DepthMode.Mesh);
    public nint SpriteDepthEdgePipeline => Pipeline(Program.SpriteDepth, DepthMode.MeshEdge);

    public GPUContext(string? preferredDriver = null, string? dataRoot = null)
    {
        _pipelineListPath = string.IsNullOrWhiteSpace(dataRoot) ? null : Path.Combine(dataRoot, "Settings", "gpu-pipelines.txt");
        string? driverHint = string.IsNullOrWhiteSpace(preferredDriver)
            ? Environment.GetEnvironmentVariable("SIMS_GPU_DRIVER")
            : preferredDriver;
        if (string.IsNullOrWhiteSpace(driverHint))
            driverHint = null;

        bool explicitDriver = driverHint is not null;
        bool windowsAuto = OperatingSystem.IsWindows() && !explicitDriver;
        string? settingsDir = windowsAuto && !string.IsNullOrWhiteSpace(dataRoot)
            ? Path.Combine(dataRoot, "Settings")
            : null;
        string? probePath = settingsDir is not null ? Path.Combine(settingsDir, "gpu-driver-probe.txt") : null;
        string? fallbackPath = settingsDir is not null ? Path.Combine(settingsDir, "gpu-driver-fallback.txt") : null;

        bool dxil = ShaderDirectory is { } shaderDir && File.Exists(Path.Combine(shaderDir, "sprite.vert.dxil"));
        uint formats = SDL_GPU_SHADERFORMAT_SPIRV | SDL_GPU_SHADERFORMAT_MSL | SDL_GPU_SHADERFORMAT_METALLIB |
            (dxil ? SDL_GPU_SHADERFORMAT_DXIL : 0);
        string? interrupted = TryReadTrimmedFile(probePath);
        string?[] drivers = windowsAuto
            // Settings > Graphics > Vulkan Renderer (on by default) puts Vulkan first: Direct3D 12 crashed
            // inside some NVIDIA drivers when many textures were uploaded at once (zooming out, moving the camera).
            ? WindowsDriverOrder(dxil, PrefersVulkanRenderer(settingsDir) ? "vulkan" : TryReadTrimmedFile(fallbackPath),
                interrupted)
            : new string?[] { driverHint };
        if (interrupted is not null)
            AppLog.Warn($"GPU recovery after failure or interruption of {interrupted}. Trying {string.Join(", ", drivers)}.");
        var failures = new List<string>();
        foreach (string? driver in drivers)
        {
            if (windowsAuto)
                TryWriteTextFile(probePath, driver!);
            try
            {
                InitializeDevice(formats, driver, validateCorePipeline: windowsAuto);
                _activeDriver = DriverName;
                _recoveryPath = probePath;
                TryDeleteFile(probePath);
                if (windowsAuto && driver != "direct3d12")
                    TryWriteTextFile(fallbackPath, driver!);
                else
                    TryDeleteFile(fallbackPath);
                return;
            }
            catch (Exception ex) when (windowsAuto)
            {
                failures.Add($"{driver}: {ex.Message}");
                AppLog.Warn($"GPU initialization failed for {driver}: {ex.Message}");
                ResetAfterFailedInitialization();
                TryDeleteFile(probePath);
            }
            catch
            {
                ReleaseNative();
                GC.SuppressFinalize(this);
                throw;
            }
        }
        TryDeleteFile(fallbackPath);
        GC.SuppressFinalize(this);
        throw new ContentError($"Could not initialize a graphics driver. {string.Join(" | ", failures)}");
    }

    internal void LogAdapter()
    {
        int version = SDL_GetVersion();
        AppLog.Info($"GPU backend={_activeDriver}, SDL={version / 1000000}.{version / 1000 % 1000}.{version % 1000}, automatic Windows recovery={_recoveryPath is not null}");
        if (UsesDirect3D11 || version < 3004000) return;
        uint props = SDL_GetGPUDeviceProperties(Device);
        if (props == 0) return;
        string Read(string key) => GpuProperty(props, "SDL.gpu.device." + key);
        AppLog.Info($"GPU adapter={Read("name")}, driver={Read("driver_name")}, version={Read("driver_version")}, info={Read("driver_info")}");
    }

    internal SDLError RuntimeFailure(string operation, string detail, string context)
    {
        if (_runtimeFailure is not null) return _runtimeFailure;
        _runtimeFailure = ReportFailure(operation, detail, context, _activeDriver, _recoveryPath);
        return _runtimeFailure;
    }

    internal static SDLError ReportFailure(string operation, string detail, string context, string driver, string? recoveryPath)
    {
        if (string.IsNullOrWhiteSpace(detail)) detail = "SDL returned no error details.";
        AppLog.Error($"GPU failure: backend={driver}, operation={operation}, {context}, stage={AppLog.CurrentStage}, error={detail}");
        if (recoveryPath is not null)
        {
            TryWriteTextFile(recoveryPath, driver);
            if (TryReadTrimmedFile(recoveryPath) == driver)
            {
                AppLog.Warn($"GPU recovery saved. Skipping {driver} on the next automatic Windows launch.");
                detail += " Restart Plumbob Engine to try another graphics driver.";
            }
            else
                AppLog.Warn($"Could not save GPU recovery to {recoveryPath}.");
        }
        AppLog.Flush();
        return new SDLError($"{operation} ({driver})", detail);
    }

    private void ResetAfterFailedInitialization()
    {
        ReleaseNative();
        Interlocked.Exchange(ref _disposed, 0);
        _owner = null!;
    }

    private static bool PrefersVulkanRenderer(string? settingsDir)
    {
        if (settingsDir is null) return true;
        try
        {
            string path = Path.Combine(settingsDir, "options.json");
            if (!File.Exists(path)) return true;
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(path));
            return !document.RootElement.TryGetProperty("vulkanRenderer", out var value) ||
                   value.ValueKind != System.Text.Json.JsonValueKind.False;
        }
        catch
        {
            return true;
        }
    }

    private void InitializeDevice(uint requestedFormats, string? driverHint, bool validateCorePipeline)
    {
        if (string.Equals(driverHint, "direct3d11", StringComparison.OrdinalIgnoreCase))
            requestedFormats = SDL_GPU_SHADERFORMAT_DXBC;
        AppLog.Info(FormattableString.Invariant(
            $"Creating GPU device (requestedFormats=0x{requestedFormats:X}, driverHint={driverHint ?? "<auto>"})..."));
        nint device = SDL_CreateGPUDevice(requestedFormats, false, driverHint);
        if (device == nint.Zero)
            throw new SDLError("SDL_CreateGPUDevice");

        _owner = new GPUDevice(device);
        _owner.Retain();

        PreferredSampleCount = SDL_GPU_SAMPLECOUNT_1;
        foreach (int candidate in new[] { SDL_GPU_SAMPLECOUNT_4, SDL_GPU_SAMPLECOUNT_2 })
        {
            if (SDL_GPUTextureSupportsSampleCount(Device, ColorFormat, candidate) &&
                SDL_GPUTextureSupportsSampleCount(Device, DepthFormat, candidate))
            {
                PreferredSampleCount = candidate;
                break;
            }
        }

        Sampler = MakeSampler(SDL_GPU_FILTER_LINEAR, SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE);
        RoofSampler = MakeSampler(SDL_GPU_FILTER_LINEAR, SDL_GPU_SAMPLERADDRESSMODE_REPEAT, SDL_GPU_SAMPLERMIPMAPMODE_LINEAR, 16f);
        AnisoSampler = MakeSampler(SDL_GPU_FILTER_LINEAR, SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE, SDL_GPU_SAMPLERMIPMAPMODE_LINEAR, 16f);
        PixelSampler = MakeSampler(SDL_GPU_FILTER_NEAREST, SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE);
        PixelRepeatSampler = MakeSampler(SDL_GPU_FILTER_NEAREST, SDL_GPU_SAMPLERADDRESSMODE_REPEAT);

        if (validateCorePipeline || UsesDirect3D11)
            _ = Pipeline(Program.Sprite, DepthMode.Flat);

        _recordedPipelines = ReadRecordedPipelines(_pipelineListPath);
        _prewarmQueue =
        [
            .. _recordedPipelines.Where(static line => !line.StartsWith("pipeline\t", StringComparison.Ordinal)),
            .. LotPassPipelines.Select(entry => FormattableString.Invariant(
                $"pipeline\t{entry.Program}\t{entry.Depth}\t{(entry.Multisampled ? PreferredSampleCount : SDL_GPU_SAMPLECOUNT_1)}\t")),
            .. _recordedPipelines.Where(static line => line.StartsWith("pipeline\t", StringComparison.Ordinal)),
        ];
    }

    private static string[] ReadRecordedPipelines(string? path)
    {
        try { return path is not null && File.Exists(path) ? File.ReadAllLines(path) : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    private void SaveRecordedPipelines()
    {
        if (_pipelineListPath is null || _usedPipelines.Count == 0)
            return;
        var merged = new SortedSet<string>(_usedPipelines, StringComparer.Ordinal);
        foreach (string line in _recordedPipelines)
        {
            if (RecordedShaderExists(line))
                merged.Add(line);
        }
        if (merged.SetEquals(_recordedPipelines))
            return;
        TryWriteTextFile(_pipelineListPath, string.Join('\n', merged) + "\n");
    }

    private static bool RecordedShaderExists(string line)
    {
        string[] fields = line.Split('\t');
        string basePath = fields[0] == "pipeline" ? fields.ElementAtOrDefault(4) ?? string.Empty : fields.ElementAtOrDefault(1) ?? string.Empty;
        return basePath.Length == 0 || File.Exists(basePath + ".spv") || File.Exists(basePath + ".msl") || File.Exists(basePath + ".metallib");
    }

    private static string? TryReadTrimmedFile(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : null; }
        catch { return null; }
    }

    private static void TryWriteTextFile(string? path, string content)
    {
        if (string.IsNullOrEmpty(path))
            return;
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, content);
        }
        catch { }
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return;
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }

    private nint MakeSampler(
        int filter,
        int address,
        int mipmapMode = SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
        float maxAnisotropy = 1f)
    {
        var info = new SDL_GPUSamplerCreateInfo
        {
            min_filter = filter,
            mag_filter = filter,
            mipmap_mode = mipmapMode,
            address_mode_u = address,
            address_mode_v = address,
            address_mode_w = address,
            max_lod = mipmapMode == SDL_GPU_SAMPLERMIPMAPMODE_LINEAR ? 1000f : 0f,
            enable_anisotropy = maxAnisotropy > 1f ? (byte)1 : (byte)0,
            max_anisotropy = maxAnisotropy,
        };
        nint sampler = SDL_CreateGPUSampler(Device, in info);
        if (sampler == nint.Zero)
            throw new SDLError("SDL_CreateGPUSampler");
        return sampler;
    }

    internal static string? ResolvedShaderDirectory => ShaderDirectory;

    private static string? _foundShaderDirectory;

    private static string? ShaderDirectory
    {
        get
        {
            string? env = Environment.GetEnvironmentVariable("SIMS_SDL_SHADERS");
            if (!string.IsNullOrEmpty(env))
                return env;
            return _foundShaderDirectory ??= SimsAssetPaths.FindShadersDirectory();
        }
    }

    public bool SupportsShaderAsset(string basePath)
    {
        if (string.IsNullOrWhiteSpace(basePath))
            return false;
        if (_shaderAssetSupport.TryGetValue(basePath, out bool known))
            return known;

        bool supported = ProbeShaderAsset(basePath);
        _shaderAssetSupport[basePath] = supported;
        return supported;
    }

    private bool ProbeShaderAsset(string basePath)
    {
        uint formats = SDL_GetGPUShaderFormats(Device);
        if (UsesDirect3D11)
            return File.Exists(basePath + ".dxbc");
        if ((formats & SDL_GPU_SHADERFORMAT_MSL) != 0)
            return File.Exists(basePath + ".msl") || File.Exists(basePath + ".metallib");
        if ((formats & SDL_GPU_SHADERFORMAT_DXIL) != 0 && File.Exists(basePath + ".dxil"))
            return true;
        if ((formats & SDL_GPU_SHADERFORMAT_SPIRV) != 0 && File.Exists(basePath + ".spv"))
            return true;
        return false;
    }

    internal static (ShaderSpec Vertex, ShaderSpec Fragment, bool Blended, bool Multiplied, bool DepthOnly) ProgramLayout(Program program) =>
        program switch
        {
            Program.GroundDepth => (
                new ShaderSpec("groundDepth.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("depthOnly.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, true),
            Program.HeightScatter => (
                new ShaderSpec("heightScatter.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("depthOnly.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, true),
            Program.SpriteBatch => (
                new ShaderSpec("spriteBatch.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("sprite.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.SpriteDepthBatch => (
                new ShaderSpec("spriteBatch.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("spriteDepth.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.Sprite => (
                new ShaderSpec("sprite.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("sprite.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.Ghost => (
                new ShaderSpec("sprite.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("ghost.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.SpriteDepth => (
                new ShaderSpec("sprite.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("spriteDepth.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.Censor => (
                new ShaderSpec("sprite.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("censor.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                false, false, false),
            Program.Terrain => (
                new ShaderSpec("terrain.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("terrain.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                false, false, false),
            Program.Placement => (
                new ShaderSpec("terrain.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("placement.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.Surface => (
                new ShaderSpec("avatar.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("surface.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.Avatar => (
                new ShaderSpec("avatar.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("avatar.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            Program.AvatarMask => (
                new ShaderSpec("avatar.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("avatarMask.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                false, false, false),
            Program.SurfaceInfoSprite => (
                new ShaderSpec("sprite.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("surfaceInfoSprite.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                false, false, false),
            Program.SurfaceInfoMesh => (
                new ShaderSpec("avatar.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("surfaceInfoMesh.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                false, false, false),
            Program.FloorDepth => (
                new ShaderSpec("avatar.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("floorDepth.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                false, false, true),
            Program.SpriteDepthAtlas => (
                new ShaderSpec("spriteAtlas.vert", SDL_GPU_SHADERSTAGE_VERTEX),
                new ShaderSpec("spriteDepthAtlas.frag", SDL_GPU_SHADERSTAGE_FRAGMENT),
                true, false, false),
            _ => throw new ArgumentOutOfRangeException(nameof(program), program, null),
        };

    internal static ShaderSpec? FindShaderSpec(string name)
    {
        foreach (Program program in Enum.GetValues<Program>())
        {
            var (vertex, fragment, _, _, _) = ProgramLayout(program);
            if (string.Equals(vertex.Name, name, StringComparison.Ordinal))
                return vertex;
            if (string.Equals(fragment.Name, name, StringComparison.Ordinal))
                return fragment;
        }
        return null;
    }

    private string? ResolveShaderSource(
        string name,
        IReadOnlyDictionary<string, string>? coreOverrides = null)
    {
        IReadOnlyDictionary<string, string> core = coreOverrides ?? _hotCoreShaders;
        if (core.TryGetValue(name, out string? hotCore))
            return hotCore;

        return ShaderDirectory is { Length: > 0 } dir
            ? Path.Combine(dir, name)
            : null;
    }

    private string ResolvePluginShaderSource(
        string basePath,
        IReadOnlyDictionary<string, string>? effectOverrides = null)
    {
        if (!_shaderFileNames.TryGetValue(basePath, out string? fileName))
        {
            fileName = Path.GetFileName(basePath);
            _shaderFileNames[basePath] = fileName;
            _activePluginShaders.Add(fileName);
        }
        IReadOnlyDictionary<string, string> eff = effectOverrides ?? _hotEffectShaders;
        return eff.TryGetValue(fileName, out string? hotEffect) ? hotEffect : basePath;
    }

    private unsafe nint CreateShaderHandle(ShaderSpec spec, string? source)
    {
        uint formats = SDL_GetGPUShaderFormats(Device);
        bool metal = (formats & SDL_GPU_SHADERFORMAT_MSL) != 0;
        bool dxil = !metal && (formats & SDL_GPU_SHADERFORMAT_DXIL) != 0 && source is not null && File.Exists(source + ".dxil");
        if (string.IsNullOrEmpty(source))
            throw new ContentError($"SDL shaders are missing: {spec.Name} (expected in {Path.Combine(AppContext.BaseDirectory, "Shaders")})");

        var reflected = SpirvReflection.TryReflectFile(source + ".spv");
        var info = new SDL_GPUShaderCreateInfo
        {
            stage = reflected?.Stage ?? spec.Stage,
            num_samplers = reflected?.Samplers ?? spec.Samplers,
            num_storage_buffers = reflected?.StorageBuffers ?? spec.StorageBuffers,
            num_uniform_buffers = reflected?.UniformBuffers ?? spec.Uniforms,
        };

        if (metal && (formats & SDL_GPU_SHADERFORMAT_METALLIB) != 0 && File.Exists(source + ".metallib"))
        {
            info.format = SDL_GPU_SHADERFORMAT_METALLIB;
            nint fromLibrary = CreateShader(spec.Name, source + ".metallib", File.ReadAllBytes(source + ".metallib"), info);
            if (fromLibrary != nint.Zero)
                return fromLibrary;
            AppLog.Warn($"Precompiled Metal shader {spec.Name} was rejected ({SDL_GetError()}); compiling its source instead.");
        }

        (string extension, info.format) = metal ? (".msl", SDL_GPU_SHADERFORMAT_MSL)
            : UsesDirect3D11 ? (".dxbc", SDL_GPU_SHADERFORMAT_DXBC)
            : dxil ? (".dxil", SDL_GPU_SHADERFORMAT_DXIL)
            : (".spv", SDL_GPU_SHADERFORMAT_SPIRV);
        string path = source + extension;
        byte[] code;
        if (metal)
        {
            string text = File.ReadAllText(path, Encoding.UTF8)
                .Replace("#include <simd/simd.h>", string.Empty, StringComparison.Ordinal);
            int byteCount = Encoding.UTF8.GetByteCount(text);
            code = new byte[byteCount + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, code, 0);
            code[byteCount] = 0;
        }
        else
        {
            code = File.ReadAllBytes(path);
        }

        nint created = CreateShader(spec.Name, path, code, info);
        if (created == nint.Zero)
            throw new SDLError($"SDL_CreateGPUShader {spec.Name}");
        return created;
    }

    private unsafe nint CreateShader(string name, string path, byte[] code, SDL_GPUShaderCreateInfo info)
    {
        if (code.Length == 0)
            throw new ContentError($"Empty SDL shader: {path}");

        ReadOnlySpan<byte> entryBytes = info.format is SDL_GPU_SHADERFORMAT_MSL or SDL_GPU_SHADERFORMAT_METALLIB ? "main0\0"u8 : "main\0"u8;
        fixed (byte* codePtr = code)
        fixed (byte* entryPtr = entryBytes)
        {
            info.code_size = (nuint)code.Length;
            info.code = (nint)codePtr;
            info.entrypoint = (nint)entryPtr;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            nint created = SDL_CreateGPUShader(Device, in info);
            ProfileCreate($"shader {name} ({Path.GetExtension(path)})", t0);
            return created;
        }
    }

    private static readonly bool ProfilesCreates = Environment.GetEnvironmentVariable("SIMS_PROFILE") is not null;
    private static double _profiledCreateMs;

    private static void ProfileCreate(string what, long start)
    {
        if (!ProfilesCreates)
            return;
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _profiledCreateMs += ms;
        AppLog.Info(FormattableString.Invariant($"GPU create {what}: {ms:F1} ms (total {_profiledCreateMs:F0} ms)"));
    }

    private nint Shader(ShaderSpec spec)
    {
        string? source = ResolveShaderSource(spec.Name);
        string key = source ?? spec.Name;
        if (_shaders.TryGetValue(key, out nint cached))
            return cached;

        nint created = CreateShaderHandle(spec, source);
        _shaders[key] = created;
        return created;
    }

    private unsafe nint CreateGraphicsPipelineHandle(
        Program program,
        DepthMode depth,
        int sampleCount,
        nint vertex,
        nint fragment,
        bool blended,
        bool multiplied,
        bool depthOnly)
    {
        var color = new SDL_GPUColorTargetDescription
        {
            format = program switch
            {
                Program.AvatarMask => MaskFormat,
                Program.SurfaceInfoSprite or Program.SurfaceInfoMesh => SurfaceInfoFormat,
                _ => ColorFormat,
            },
            blend_state = depth is DepthMode.MeshDepthPrepass or DepthMode.MeshDepthBack or DepthMode.DepthReset
                ? new SDL_GPUColorTargetBlendState
                {
                    enable_blend = 0,
                    enable_color_write_mask = 1,
                    color_write_mask = 0,
                }
                : new SDL_GPUColorTargetBlendState
                {
                    enable_blend = blended ? (byte)1 : (byte)0,
                    src_color_blendfactor = SDL_GPU_BLENDFACTOR_ONE,
                    dst_color_blendfactor = SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                    color_blend_op = SDL_GPU_BLENDOP_ADD,
                    src_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ONE,
                    dst_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                    alpha_blend_op = SDL_GPU_BLENDOP_ADD,
                },
        };
        if (multiplied && depth is not (DepthMode.MeshDepthPrepass or DepthMode.MeshDepthBack))
        {
            // Double modulate blend: ambient is written at half scale so lamps brighten.
            color.blend_state.src_color_blendfactor = SDL_GPU_BLENDFACTOR_DST_COLOR;
            color.blend_state.dst_color_blendfactor = SDL_GPU_BLENDFACTOR_SRC_COLOR;
            color.blend_state.src_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ZERO;
            color.blend_state.dst_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ONE;
        }

        bool noDepth = multiplied || program == Program.Censor;

        SDL_GPUColorTargetDescription* targets = stackalloc SDL_GPUColorTargetDescription[1];
        targets[0] = color;

        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertex,
            fragment_shader = fragment,
            primitive_type = program == Program.HeightScatter ? SDL_GPU_PRIMITIVETYPE_POINTLIST : SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState
            {
                fill_mode = SDL_GPU_FILLMODE_FILL,
                cull_mode = SDL_GPU_CULLMODE_NONE,
            },
            multisample_state = new SDL_GPUMultisampleState
            {
                sample_count = sampleCount,
            },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                enable_depth_test = !noDepth ? (byte)1 : (byte)0,
                enable_depth_write = (depth is DepthMode.Mesh or DepthMode.MeshDepthPrepass or DepthMode.MeshDepthBack or DepthMode.DepthReset && !noDepth && program is not (Program.AvatarMask or Program.SurfaceInfoSprite or Program.SurfaceInfoMesh)) ? (byte)1 : (byte)0,
                compare_op = depth is DepthMode.Flat or DepthMode.DepthReset ? SDL_GPU_COMPAREOP_ALWAYS
                    : depth == DepthMode.MeshEqual ? SDL_GPU_COMPAREOP_EQUAL
                    : depth == DepthMode.MeshDepthBack ? SDL_GPU_COMPAREOP_GREATER_OR_EQUAL
                    : SDL_GPU_COMPAREOP_LESS_OR_EQUAL,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = depthOnly ? nint.Zero : (nint)targets,
                num_color_targets = depthOnly ? 0u : 1u,
                depth_stencil_format = DepthFormat,
                has_depth_stencil_target = !noDepth ? (byte)1 : (byte)0,
            },
        };
        if (depthOnly)
        {
            info.depth_stencil_state.enable_depth_write = 1;
            info.depth_stencil_state.compare_op = SDL_GPU_COMPAREOP_LESS_OR_EQUAL;
        }

        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        nint created = SDL_CreateGPUGraphicsPipeline(Device, in info);
        ProfileCreate($"pipeline {program}-{depth}-{sampleCount}", t0);
        if (created == nint.Zero)
            throw new SDLError($"SDL_CreateGPUGraphicsPipeline {program}-{depth}-{sampleCount}");
        return created;
    }

    internal static uint ResolveTextureFormat(SimsNative.Plugins.PluginTextureFormat format) => format switch
    {
        SimsNative.Plugins.PluginTextureFormat.ColorSrgb8 => ColorFormat,
        SimsNative.Plugins.PluginTextureFormat.Float16Rgba => LiftFormat,
        SimsNative.Plugins.PluginTextureFormat.MaskR8 => MaskFormat,
        SimsNative.Plugins.PluginTextureFormat.Depth32Float => DepthFormat,
        _ => ColorFormat,
    };

    private unsafe nint CreateFullscreenPluginPipelineHandle(
        nint vertex,
        nint fragment,
        uint targetFormat,
        SimsNative.Plugins.PluginBlendMode blendMode,
        uint secondaryFormat)
    {
        var blend = blendMode switch
        {
            SimsNative.Plugins.PluginBlendMode.AlphaPremultiplied => new SDL_GPUColorTargetBlendState
            {
                enable_blend = 1,
                src_color_blendfactor = SDL_GPU_BLENDFACTOR_ONE,
                dst_color_blendfactor = SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                color_blend_op = SDL_GPU_BLENDOP_ADD,
                src_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ONE,
                dst_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
                alpha_blend_op = SDL_GPU_BLENDOP_ADD,
            },
            SimsNative.Plugins.PluginBlendMode.DoubleModulate => new SDL_GPUColorTargetBlendState
            {
                enable_blend = 1,
                src_color_blendfactor = SDL_GPU_BLENDFACTOR_DST_COLOR,
                dst_color_blendfactor = SDL_GPU_BLENDFACTOR_SRC_COLOR,
                color_blend_op = SDL_GPU_BLENDOP_ADD,
                src_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ZERO,
                dst_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ONE,
                alpha_blend_op = SDL_GPU_BLENDOP_ADD,
            },
            _ => default,
        };

        int targetCount = secondaryFormat != 0 ? 2 : 1;
        SDL_GPUColorTargetDescription* targets = stackalloc SDL_GPUColorTargetDescription[2];
        targets[0] = new SDL_GPUColorTargetDescription
        {
            format = targetFormat,
            blend_state = blend,
        };
        if (secondaryFormat != 0)
        {
            targets[1] = new SDL_GPUColorTargetDescription { format = secondaryFormat };
        }

        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertex,
            fragment_shader = fragment,
            primitive_type = SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState
            {
                fill_mode = SDL_GPU_FILLMODE_FILL,
                cull_mode = SDL_GPU_CULLMODE_NONE,
            },
            multisample_state = new SDL_GPUMultisampleState
            {
                sample_count = SDL_GPU_SAMPLECOUNT_1,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = (nint)targets,
                num_color_targets = (uint)targetCount,
                depth_stencil_format = DepthFormat,
                has_depth_stencil_target = 0,
            },
        };

        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        nint created = SDL_CreateGPUGraphicsPipeline(Device, in info);
        ProfileCreate($"pipeline plugin-{targetFormat}-{blendMode}-{secondaryFormat}", t0);
        if (created == nint.Zero)
            throw new SDLError("SDL_CreateGPUGraphicsPipeline plugin fullscreen");
        return created;
    }

    public nint FullscreenPluginPipeline(
        string fragmentBasePath,
        uint targetFormat,
        SimsNative.Plugins.PluginBlendMode blendMode,
        uint secondaryFormat = 0)
    {
        string resolvedFrag = ResolvePluginShaderSource(fragmentBasePath);
        var key = new PluginPipelineKey(resolvedFrag, targetFormat, blendMode, secondaryFormat);
        if (_pluginPipelines.TryGetValue(key, out nint cached))
            return cached;

        nint vertex = Shader(new ShaderSpec("fullscreen.vert", SDL_GPU_SHADERSTAGE_VERTEX));
        if (!_shaders.TryGetValue(resolvedFrag, out nint fragment))
        {
            fragment = CreateShaderHandle(new ShaderSpec(Path.GetFileName(fragmentBasePath), SDL_GPU_SHADERSTAGE_FRAGMENT), resolvedFrag);
            _shaders[resolvedFrag] = fragment;
        }

        nint created = CreateFullscreenPluginPipelineHandle(vertex, fragment, targetFormat, blendMode, secondaryFormat);
        _pluginPipelines[key] = created;
        _usedPipelines.Add(FormattableString.Invariant($"plugin\t{fragmentBasePath}\t{targetFormat}\t{blendMode}\t{secondaryFormat}"));
        _pluginPipelineShaderHandles[key] = (vertex, fragment);
        return created;
    }

    public nint FullscreenDepthCopyPipeline(string fragmentBasePath, int sampleCount)
    {
        string resolvedFrag = ResolvePluginShaderSource(fragmentBasePath);
        if (_depthCopyPipelines.TryGetValue((resolvedFrag, sampleCount), out nint cached))
            return cached;

        nint vertex = Shader(new ShaderSpec("fullscreen.vert", SDL_GPU_SHADERSTAGE_VERTEX));
        if (!_shaders.TryGetValue(resolvedFrag, out nint fragment))
        {
            fragment = CreateShaderHandle(new ShaderSpec(Path.GetFileName(fragmentBasePath), SDL_GPU_SHADERSTAGE_FRAGMENT), resolvedFrag);
            _shaders[resolvedFrag] = fragment;
        }

        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertex,
            fragment_shader = fragment,
            primitive_type = SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            rasterizer_state = new SDL_GPURasterizerState
            {
                fill_mode = SDL_GPU_FILLMODE_FILL,
                cull_mode = SDL_GPU_CULLMODE_NONE,
            },
            multisample_state = new SDL_GPUMultisampleState { sample_count = sampleCount },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                enable_depth_test = 1,
                enable_depth_write = 1,
                compare_op = SDL_GPU_COMPAREOP_ALWAYS,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                num_color_targets = 0,
                depth_stencil_format = DepthFormat,
                has_depth_stencil_target = 1,
            },
        };

        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        nint created = SDL_CreateGPUGraphicsPipeline(Device, in info);
        ProfileCreate($"pipeline depthcopy-{sampleCount}", t0);
        if (created == nint.Zero)
            throw new SDLError("SDL_CreateGPUGraphicsPipeline depth copy");
        _depthCopyPipelines[(resolvedFrag, sampleCount)] = created;
        _usedPipelines.Add(FormattableString.Invariant($"depthcopy\t{fragmentBasePath}\t{sampleCount}"));
        return created;
    }

    public nint Pipeline(Program program, DepthMode depth, int sampleCount = SDL_GPU_SAMPLECOUNT_1, string? fragmentOverrideBasePath = null)
    {
        string resolvedOverride = !string.IsNullOrEmpty(fragmentOverrideBasePath) && SupportsShaderAsset(fragmentOverrideBasePath)
            ? ResolvePluginShaderSource(fragmentOverrideBasePath)
            : string.Empty;
        var key = new PipelineKey(program, depth, sampleCount, resolvedOverride);
        if (_pipelines.TryGetValue(key, out nint cached))
            return cached;

        var (vertexSpec, fragmentSpec, blended, multiplied, depthOnly) = ProgramLayout(program);
        nint vertex = Shader(vertexSpec);
        nint fragment;
        if (resolvedOverride.Length > 0)
        {
            if (!_shaders.TryGetValue(resolvedOverride, out fragment))
            {
                fragment = CreateShaderHandle(fragmentSpec, resolvedOverride);
                _shaders[resolvedOverride] = fragment;
            }
        }
        else
        {
            fragment = Shader(fragmentSpec);
        }
        nint created = CreateGraphicsPipelineHandle(program, depth, sampleCount, vertex, fragment, blended, multiplied, depthOnly);
        _pipelines[key] = created;
        _usedPipelines.Add(FormattableString.Invariant($"pipeline\t{program}\t{depth}\t{sampleCount}\t{(resolvedOverride.Length > 0 ? fragmentOverrideBasePath : string.Empty)}"));
        _pipelineShaderHandles[key] = (vertex, fragment);
        return created;
    }

    private static readonly (Program Program, DepthMode Depth, bool Multisampled)[] LotPassPipelines =
    [
        (Program.Terrain, DepthMode.Flat, true),
        (Program.Surface, DepthMode.Flat, true),
        (Program.Sprite, DepthMode.Flat, true),
        (Program.SpriteDepth, DepthMode.Mesh, true),
        (Program.Avatar, DepthMode.Mesh, true),
        (Program.SpriteDepth, DepthMode.MeshEdge, true),
        (Program.Placement, DepthMode.Flat, true),
        (Program.Surface, DepthMode.Mesh, true),
        (Program.Terrain, DepthMode.Flat, false),
        (Program.Surface, DepthMode.Flat, false),
        (Program.SpriteDepth, DepthMode.Mesh, false),
        (Program.SpriteDepth, DepthMode.MeshEdge, false),
        (Program.Sprite, DepthMode.Flat, false),
        (Program.Avatar, DepthMode.Mesh, false),
    ];

    public void PrewarmPipelines(TimeSpan budget)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_prewarmed < _prewarmQueue.Length && System.Diagnostics.Stopwatch.GetElapsedTime(start) < budget)
        {
            string line = _prewarmQueue[_prewarmed++];
            try
            {
                PrewarmPipeline(line);
            }
            catch (Exception ex) when (ex is ContentError or SDLError or IOException or FormatException or ArgumentException)
            {
                AppLog.Warn($"Skipped warming GPU pipeline ({line.Replace('\t', ' ')}): {ex.Message}");
            }
        }
    }

    private void PrewarmPipeline(string line)
    {
        string[] f = line.Split('\t');
        if (!RecordedShaderExists(line))
            return;
        switch (f[0])
        {
            case "pipeline" when f.Length == 5:
                if (f[4].Length == 0 || SupportsShaderAsset(f[4]))
                    Pipeline(Enum.Parse<Program>(f[1]), Enum.Parse<DepthMode>(f[2]), int.Parse(f[3], CultureInfo.InvariantCulture), f[4].Length > 0 ? f[4] : null);
                break;
            case "plugin" when f.Length == 5 && SupportsShaderAsset(f[1]):
                FullscreenPluginPipeline(f[1], uint.Parse(f[2], CultureInfo.InvariantCulture), Enum.Parse<SimsNative.Plugins.PluginBlendMode>(f[3]), uint.Parse(f[4], CultureInfo.InvariantCulture));
                break;
            case "depthcopy" when f.Length == 3 && SupportsShaderAsset(f[1]):
                FullscreenDepthCopyPipeline(f[1], int.Parse(f[2], CultureInfo.InvariantCulture));
                break;
        }
    }

    public bool TryHotReloadShaders(
        IReadOnlyDictionary<string, string>? coreUpdates,
        IReadOnlyDictionary<string, string>? effectUpdates,
        Action waitForGpuIdle,
        out string? error)
    {
        ArgumentNullException.ThrowIfNull(waitForGpuIdle);

        var nextCore = new Dictionary<string, string>(_hotCoreShaders, StringComparer.Ordinal);
        var nextEffect = new Dictionary<string, string>(_hotEffectShaders, StringComparer.Ordinal);
        var changedNames = new HashSet<string>(StringComparer.Ordinal);

        if (coreUpdates is not null)
        {
            foreach (var (name, path) in coreUpdates)
            {
                nextCore[name] = path;
                changedNames.Add(name);
            }
        }

        if (effectUpdates is not null)
        {
            foreach (var (name, path) in effectUpdates)
            {
                nextEffect[name] = path;
                changedNames.Add(name);
            }
        }

        return ApplyHotShaderState(nextCore, nextEffect, changedNames, waitForGpuIdle, out error);
    }

    public bool ResetHotShaders(Action waitForGpuIdle, out string? error)
    {
        ArgumentNullException.ThrowIfNull(waitForGpuIdle);
        var changedNames = new HashSet<string>(_hotCoreShaders.Keys, StringComparer.Ordinal);
        changedNames.UnionWith(_hotEffectShaders.Keys);
        if (changedNames.Count == 0)
        {
            error = null;
            return true;
        }

        return ApplyHotShaderState(
            new Dictionary<string, string>(StringComparer.Ordinal),
            new Dictionary<string, string>(StringComparer.Ordinal),
            changedNames,
            waitForGpuIdle,
            out error);
    }

    private bool ApplyHotShaderState(
        Dictionary<string, string> nextCore,
        Dictionary<string, string> nextEffect,
        HashSet<string> changedNames,
        Action waitForGpuIdle,
        out string? error)
    {
        var stagedShaders = new Dictionary<string, nint>(StringComparer.Ordinal);
        var stagedPipelines = new Dictionary<PipelineKey, (nint Pipeline, nint Vertex, nint Fragment)>();

        nint ResolveOrStageShader(ShaderSpec spec, string? explicitSource = null)
        {
            string? source = explicitSource ?? ResolveShaderSource(spec.Name, nextCore);
            string key = source ?? spec.Name;
            if (stagedShaders.TryGetValue(key, out nint staged))
                return staged;
            if (_shaders.TryGetValue(key, out nint existing))
                return existing;
            nint created = CreateShaderHandle(spec, source);
            stagedShaders[key] = created;
            return created;
        }

        try
        {
            foreach (string name in changedNames)
            {
                int fallbackStage = name.EndsWith(".vert", StringComparison.OrdinalIgnoreCase)
                    ? SDL_GPU_SHADERSTAGE_VERTEX
                    : SDL_GPU_SHADERSTAGE_FRAGMENT;
                ShaderSpec spec = FindShaderSpec(name) ?? new ShaderSpec(name, fallbackStage);
                if (nextCore.TryGetValue(name, out string? corePath))
                    _ = ResolveOrStageShader(spec, corePath);
                if (nextEffect.TryGetValue(name, out string? effectPath))
                    _ = ResolveOrStageShader(spec, effectPath);
            }

            foreach (PipelineKey key in _pipelines.Keys)
            {
                var (vertexSpec, fragmentSpec, blended, multiplied, depthOnly) = ProgramLayout(key.Program);
                string fragName = key.FragmentOverride.Length > 0 ? Path.GetFileName(key.FragmentOverride) : fragmentSpec.Name;
                if (!changedNames.Contains(vertexSpec.Name) && !changedNames.Contains(fragName))
                    continue;

                nint vertex = ResolveOrStageShader(vertexSpec);
                string? fragSource = key.FragmentOverride.Length > 0
                    ? (nextEffect.TryGetValue(fragName, out string? hotFrag) ? hotFrag : key.FragmentOverride)
                    : null;
                nint fragment = ResolveOrStageShader(fragmentSpec, fragSource);
                nint pipeline = CreateGraphicsPipelineHandle(
                    key.Program,
                    key.Depth,
                    key.SampleCount,
                    vertex,
                    fragment,
                    blended,
                    multiplied,
                    depthOnly);
                stagedPipelines[key] = (pipeline, vertex, fragment);
            }
        }
        catch (Exception ex)
        {
            foreach (var entry in stagedPipelines.Values)
                SDL_ReleaseGPUGraphicsPipeline(Device, entry.Pipeline);
            foreach (nint shader in stagedShaders.Values)
                SDL_ReleaseGPUShader(Device, shader);
            error = ex.Message;
            return false;
        }

        waitForGpuIdle();

        var oldPipelines = new List<nint>();
        foreach (nint p in _pluginPipelines.Values)
            oldPipelines.Add(p);
        _pluginPipelines.Clear();
        _pluginPipelineShaderHandles.Clear();
        oldPipelines.AddRange(_depthCopyPipelines.Values);
        _depthCopyPipelines.Clear();

        foreach (var (key, staged) in stagedPipelines)
        {
            if (_pipelines.TryGetValue(key, out nint previous))
                oldPipelines.Add(previous);
            _pipelines[key] = staged.Pipeline;
            _pipelineShaderHandles[key] = (staged.Vertex, staged.Fragment);
        }

        _hotCoreShaders.Clear();
        foreach (var (k, v) in nextCore)
            _hotCoreShaders[k] = v;
        _hotEffectShaders.Clear();
        foreach (var (k, v) in nextEffect)
            _hotEffectShaders[k] = v;
        _shaderAssetSupport.Clear();

        foreach (var (k, h) in stagedShaders)
            _shaders[k] = h;

        var keepShaders = new HashSet<nint>();
        foreach (var (v, f) in _pipelineShaderHandles.Values)
        {
            keepShaders.Add(v);
            keepShaders.Add(f);
        }
        foreach (string path in _hotCoreShaders.Values)
        {
            if (_shaders.TryGetValue(path, out nint h))
                keepShaders.Add(h);
        }
        foreach (string path in _hotEffectShaders.Values)
        {
            if (_shaders.TryGetValue(path, out nint h))
                keepShaders.Add(h);
        }
        foreach (Program program in Enum.GetValues<Program>())
        {
            var (vertexSpec, fragmentSpec, _, _, _) = ProgramLayout(program);
            if (ResolveShaderSource(vertexSpec.Name) is { } vs && _shaders.TryGetValue(vs, out nint vh))
                keepShaders.Add(vh);
            if (ResolveShaderSource(fragmentSpec.Name) is { } fs && _shaders.TryGetValue(fs, out nint fh))
                keepShaders.Add(fh);
        }

        var oldShaders = new List<nint>();
        var removedShaderKeys = new List<string>();
        foreach (var (k, h) in _shaders)
        {
            if (!keepShaders.Contains(h))
            {
                removedShaderKeys.Add(k);
                oldShaders.Add(h);
            }
        }
        foreach (string k in removedShaderKeys)
            _shaders.Remove(k);

        foreach (nint pipeline in oldPipelines)
            SDL_ReleaseGPUGraphicsPipeline(Device, pipeline);
        foreach (nint shader in oldShaders)
            SDL_ReleaseGPUShader(Device, shader);

        error = null;
        return true;
    }

    public static uint CalcMipLevels(int width, int height) =>
        (uint)(1 + BitOperations.Log2((uint)Math.Max(1, Math.Max(width, height))));

    public GPUTexture MakeTexture(
        int width,
        int height,
        uint format,
        uint usage,
        uint numLevels = 1,
        int sampleCount = SDL_GPU_SAMPLECOUNT_1)
    {
        uint clampedLevels = Math.Max(1u, numLevels);
        var info = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPU_TEXTURETYPE_2D,
            format = format,
            usage = usage,
            width = (uint)Math.Max(1, width),
            height = (uint)Math.Max(1, height),
            layer_count_or_depth = 1,
            num_levels = clampedLevels,
            sample_count = sampleCount,
        };
        nint texture = SDL_CreateGPUTexture(Device, in info);
        if (texture == nint.Zero)
            throw new SDLError("SDL_CreateGPUTexture");
        if (_clearNewTargets && (usage & (SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET)) != 0)
            ClearNewTarget(texture, usage, clampedLevels);
        return new GPUTexture(texture, width, height, format, _owner, numLevels: clampedLevels, sampleCount: sampleCount);
    }

    // Direct3D 12 hands out new render targets zero-filled; Vulkan leaves whatever was in that memory
    // before, often pixels of earlier frames. Several passes (the Seasons pack's cached layers in
    // particular) start from a fresh target and showed those leftovers as dots and ghosts, so on Vulkan
    // new targets are cleared to zero once, like Direct3D does.
    private bool? _clearNewTargetsCached;
    private bool _clearNewTargets => _clearNewTargetsCached ??=
        string.Equals(DriverName, "vulkan", StringComparison.OrdinalIgnoreCase);

    private unsafe void ClearNewTarget(nint texture, uint usage, uint levels)
    {
        nint command = SDL_AcquireGPUCommandBuffer(Device);
        if (command == nint.Zero)
            return;
        bool depth = (usage & SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET) != 0;
        for (uint level = 0; level < levels; level++)
        {
            nint pass;
            if (depth)
            {
                var target = new SDL_GPUDepthStencilTargetInfo
                {
                    texture = texture,
                    clear_depth = 0f,
                    load_op = SDL_GPU_LOADOP_CLEAR,
                    store_op = SDL_GPU_STOREOP_STORE,
                    stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
                    stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
                    mip_level = (byte)level,
                };
                pass = SDL_BeginGPURenderPass(command, null, 0, &target);
            }
            else
            {
                var target = new SDL_GPUColorTargetInfo
                {
                    texture = texture,
                    mip_level = level,
                    clear_color = new SDL_FColor { r = 0f, g = 0f, b = 0f, a = 0f },
                    load_op = SDL_GPU_LOADOP_CLEAR,
                    store_op = SDL_GPU_STOREOP_STORE,
                };
                pass = SDL_BeginGPURenderPass(command, &target, 1, null);
            }
            if (pass != nint.Zero)
                SDL_EndGPURenderPass(pass);
        }
        _ = SDL_SubmitGPUCommandBuffer(command);
    }

    public GPUTexture UploadDataTexture(int width, int height, ReadOnlySpan<byte> pixels)
    {
        GPUTexture texture = MakeTexture(width, height, SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM, SDL_GPU_TEXTUREUSAGE_SAMPLER);
        try
        {
            byte[] copyBytes = pixels.ToArray();
            ReadOnlyMemory<byte>[] chunks = [copyBytes];
            Upload(chunks, (copy, transfer, offsets) =>
            {
                var source = new SDL_GPUTextureTransferInfo
                {
                    transfer_buffer = transfer,
                    offset = offsets[0],
                    pixels_per_row = (uint)width,
                    rows_per_layer = (uint)height,
                };
                var region = new SDL_GPUTextureRegion
                {
                    texture = texture.Handle,
                    w = (uint)width,
                    h = (uint)height,
                    d = 1,
                };
                SDL_UploadToGPUTexture(copy, in source, in region, false);
            });
            return texture;
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    public List<GPUTexture> UploadTextures(IReadOnlyList<(int Width, int Height, bool Depth8, byte[] Pixels)> images) =>
        UploadTextures(images, ReadOnlySpan<bool>.Empty);

    public List<GPUTexture> UploadTextures(
        IReadOnlyList<(int Width, int Height, bool Depth8, byte[] Pixels)> images,
        ReadOnlySpan<bool> mipmapped)
    {
        var result = new List<GPUTexture>(images.Count);
        if (images.Count == 0)
            return result;

        try
        {
            var numLevelsPerImage = new uint[images.Count];
            int mipmappedCount = 0;
            long totalMipPixels = 0;
            for (int i = 0; i < images.Count; i++)
            {
                var image = images[i];
                bool wantMips = !image.Depth8
                    && i < mipmapped.Length
                    && mipmapped[i]
                    && (image.Width > 1 || image.Height > 1);
                uint numLevels = wantMips ? CalcMipLevels(image.Width, image.Height) : 1u;
                numLevelsPerImage[i] = numLevels;
                if (numLevels > 1)
                {
                    mipmappedCount++;
                    totalMipPixels += (long)image.Width * image.Height;
                }

                result.Add(MakeTexture(
                    image.Width,
                    image.Height,
                    image.Depth8 ? SDL_GPU_TEXTUREFORMAT_R8_UNORM : ColorFormat,
                    SDL_GPU_TEXTUREUSAGE_SAMPLER,
                    numLevels: numLevels));
            }

            var mipChains = mipmappedCount > 0 ? new byte[]?[images.Count][] : null;
            if (mipChains is not null)
            {
                if (mipmappedCount > 1 && totalMipPixels >= 32768)
                {
                    Parallel.For(0, images.Count, i =>
                    {
                        uint numLevels = numLevelsPerImage[i];
                        if (numLevels <= 1) return;
                        var image = images[i];
                        var chain = new byte[numLevels - 1][];
                        int lw = image.Width;
                        int lh = image.Height;
                        byte[] cur = image.Pixels;
                        for (uint level = 1; level < numLevels; level++)
                        {
                            cur = SimsSDL.Core.SpritePixels.DownsamplePremultipliedSrgbBox(cur, lw, lh);
                            lw = Math.Max(1, lw >> 1);
                            lh = Math.Max(1, lh >> 1);
                            chain[level - 1] = cur;
                        }
                        mipChains[i] = chain;
                    });
                }
                else
                {
                    for (int i = 0; i < images.Count; i++)
                    {
                        uint numLevels = numLevelsPerImage[i];
                        if (numLevels <= 1) continue;
                        var image = images[i];
                        var chain = new byte[numLevels - 1][];
                        int lw = image.Width;
                        int lh = image.Height;
                        byte[] cur = image.Pixels;
                        for (uint level = 1; level < numLevels; level++)
                        {
                            cur = SimsSDL.Core.SpritePixels.DownsamplePremultipliedSrgbBox(cur, lw, lh);
                            lw = Math.Max(1, lw >> 1);
                            lh = Math.Max(1, lh >> 1);
                            chain[level - 1] = cur;
                        }
                        mipChains[i] = chain;
                    }
                }
            }

            var chunks = new List<ReadOnlyMemory<byte>>();
            var uploads = new List<(int TexIndex, uint MipLevel, int Width, int Height, int ChunkIndex)>();
            int batchBytes = 0;

            void FlushUploadBatch()
            {
                if (uploads.Count == 0)
                    return;
                Upload(CollectionsMarshal.AsSpan(chunks), (copy, transfer, offsets) =>
                {
                    foreach (var item in uploads)
                    {
                        var source = new SDL_GPUTextureTransferInfo
                        {
                            transfer_buffer = transfer,
                            offset = offsets[item.ChunkIndex],
                            pixels_per_row = (uint)item.Width,
                            rows_per_layer = (uint)item.Height,
                        };
                        var region = new SDL_GPUTextureRegion
                        {
                            texture = result[item.TexIndex].Handle,
                            mip_level = item.MipLevel,
                            w = (uint)item.Width,
                            h = (uint)item.Height,
                            d = 1,
                        };
                        SDL_UploadToGPUTexture(copy, in source, in region, false);
                    }
                });
                chunks.Clear();
                uploads.Clear();
                batchBytes = 0;
            }

            void EnqueueSlice(int texIndex, uint mipLevel, int width, int height, byte[] pixels)
            {
                int aligned = (pixels.Length + 3) & ~3;
                if (uploads.Count > 0 && batchBytes + aligned > MaxPooledTransferBufferBytes)
                    FlushUploadBatch();
                int chunkIndex = chunks.Count;
                chunks.Add(pixels);
                uploads.Add((texIndex, mipLevel, width, height, chunkIndex));
                batchBytes += aligned;
            }

            for (int i = 0; i < images.Count; i++)
            {
                var image = images[i];
                uint numLevels = numLevelsPerImage[i];
                int levelWidth = image.Width;
                int levelHeight = image.Height;
                EnqueueSlice(i, 0u, levelWidth, levelHeight, image.Pixels);

                if (numLevels > 1 && mipChains?[i] is { } chain)
                {
                    for (uint level = 1; level < numLevels; level++)
                    {
                        levelWidth = Math.Max(1, levelWidth >> 1);
                        levelHeight = Math.Max(1, levelHeight >> 1);
                        EnqueueSlice(i, level, levelWidth, levelHeight, chain[level - 1]!);
                    }
                }
            }

            FlushUploadBatch();
            return result;
        }
        catch
        {
            foreach (GPUTexture texture in result)
                texture.Dispose();
            throw;
        }
    }

    public GPUBuffer? MakeStorageBuffer<TElement>(List<TElement> elements)
        where TElement : unmanaged
    {
        ArgumentNullException.ThrowIfNull(elements);
        return MakeStorageBuffer<TElement>(CollectionsMarshal.AsSpan(elements));
    }

    public GPUBuffer? MakeStorageBuffer<TElement>(TElement[] elements)
        where TElement : unmanaged
    {
        ArgumentNullException.ThrowIfNull(elements);
        return MakeStorageBuffer<TElement>(elements.AsSpan());
    }

    public GPUBuffer? MakeStorageBuffer<TElement>(IReadOnlyList<TElement> elements)
        where TElement : unmanaged
    {
        ArgumentNullException.ThrowIfNull(elements);
        if (elements.Count == 0)
            return null;
        if (elements is List<TElement> list)
            return MakeStorageBuffer<TElement>(CollectionsMarshal.AsSpan(list));
        if (elements is TElement[] array)
            return MakeStorageBuffer<TElement>(array.AsSpan());
        var copy = new TElement[elements.Count];
        for (int i = 0; i < copy.Length; i++)
            copy[i] = elements[i];
        return MakeStorageBuffer<TElement>(copy.AsSpan());
    }

    public unsafe GPUBuffer? MakeStorageBuffer<TElement>(ReadOnlySpan<TElement> elements)
        where TElement : unmanaged
    {
        if (elements.IsEmpty)
            return null;

        ReadOnlySpan<byte> rawBytes = MemoryMarshal.AsBytes(elements);
        byte[] data = rawBytes.ToArray();
        var info = new SDL_GPUBufferCreateInfo
        {
            usage = SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ,
            size = (uint)data.Length,
        };
        nint buffer = SDL_CreateGPUBuffer(Device, in info);
        if (buffer == nint.Zero)
            throw new SDLError("SDL_CreateGPUBuffer");

        var result = new GPUBuffer(buffer, elements.Length, _owner, data.Length);
        try
        {
            UploadBufferBytes(result, rawBytes, cycle: false);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public unsafe GPUBuffer MakeStorageBufferCapacity<TElement>(int capacity)
        where TElement : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        long totalBytes = checked((long)capacity * sizeof(TElement));
        var info = new SDL_GPUBufferCreateInfo
        {
            usage = SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ,
            size = checked((uint)totalBytes),
        };
        nint buffer = SDL_CreateGPUBuffer(Device, in info);
        if (buffer == nint.Zero)
            throw new SDLError("SDL_CreateGPUBuffer");
        return new GPUBuffer(buffer, capacity, _owner, totalBytes);
    }

    public unsafe void UploadIntoBuffer<TElement>(GPUBuffer target, ReadOnlySpan<TElement> elements)
        where TElement : unmanaged
    {
        ArgumentNullException.ThrowIfNull(target);
        if (elements.IsEmpty)
            return;

        ReadOnlySpan<byte> rawBytes = MemoryMarshal.AsBytes(elements);
        if (rawBytes.Length > target.ByteSize)
            throw new ArgumentOutOfRangeException(nameof(elements), $"Upload of {rawBytes.Length} bytes exceeds buffer size {target.ByteSize}.");

        UploadBufferBytes(target, rawBytes, cycle: false);
    }

    private const int MaxPooledTransferBufferBytes = 8 * 1024 * 1024;
    private const int MaxPooledTransferBuffers = 8;
    private readonly object _transferPoolLock = new();
    private readonly List<(nint Handle, int Capacity)> _uploadTransferPool = [];
    private readonly List<(nint Handle, int Capacity)> _batchRentedTransfers = [];

    private nint RentUploadTransferBuffer(int minBytes, out int capacity, out bool mapCycle)
    {
        if (minBytes <= MaxPooledTransferBufferBytes)
        {
            lock (_transferPoolLock)
            {
                if (_disposed == 0)
                {
                    int bestIdx = -1;
                    int bestCap = int.MaxValue;
                    for (int i = 0; i < _uploadTransferPool.Count; i++)
                    {
                        int cap = _uploadTransferPool[i].Capacity;
                        if (cap >= minBytes && cap < bestCap)
                        {
                            bestCap = cap;
                            bestIdx = i;
                        }
                    }
                    if (bestIdx >= 0)
                    {
                        var chosen = _uploadTransferPool[bestIdx];
                        _uploadTransferPool.RemoveAt(bestIdx);
                        capacity = chosen.Capacity;
                        mapCycle = true;
                        return chosen.Handle;
                    }
                }
            }
        }

        int targetCap = minBytes <= MaxPooledTransferBufferBytes
            ? (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(65536, minBytes))
            : minBytes;
        var info = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = (uint)targetCap,
        };
        nint created = SDL_CreateGPUTransferBuffer(Device, in info);
        if (created == nint.Zero)
            throw new SDLError("SDL_CreateGPUTransferBuffer");
        capacity = targetCap;
        mapCycle = false;
        return created;
    }

    private void ReturnUploadTransferBuffer(nint handle, int capacity, bool deferForBatch)
    {
        if (handle == nint.Zero)
            return;
        if (capacity > MaxPooledTransferBufferBytes)
        {
            nint dev = Device;
            if (dev != nint.Zero)
                SDL_ReleaseGPUTransferBuffer(dev, handle);
            return;
        }
        if (deferForBatch)
        {
            _batchRentedTransfers.Add((handle, capacity));
            return;
        }
        ReturnTransferToPoolCore(handle, capacity);
    }

    private void ReturnTransferToPoolCore(nint handle, int capacity)
    {
        nint toRelease = nint.Zero;
        lock (_transferPoolLock)
        {
            if (_disposed != 0)
            {
                toRelease = handle;
            }
            else if (_uploadTransferPool.Count < MaxPooledTransferBuffers)
            {
                _uploadTransferPool.Add((handle, capacity));
            }
            else
            {
                int smallestIdx = -1;
                int smallestCap = capacity;
                for (int i = 0; i < _uploadTransferPool.Count; i++)
                {
                    if (_uploadTransferPool[i].Capacity < smallestCap)
                    {
                        smallestCap = _uploadTransferPool[i].Capacity;
                        smallestIdx = i;
                    }
                }
                if (smallestIdx >= 0)
                {
                    toRelease = _uploadTransferPool[smallestIdx].Handle;
                    _uploadTransferPool[smallestIdx] = (handle, capacity);
                }
                else
                {
                    toRelease = handle;
                }
            }
        }
        if (toRelease != nint.Zero)
        {
            nint dev = Device;
            if (dev != nint.Zero)
                SDL_ReleaseGPUTransferBuffer(dev, toRelease);
        }
    }

    private unsafe void UploadBufferBytes(GPUBuffer target, ReadOnlySpan<byte> rawBytes, bool cycle)
    {
        if (rawBytes.IsEmpty)
            return;

        int minSize = Math.Max(4, (rawBytes.Length + 3) & ~3);
        nint transfer = RentUploadTransferBuffer(minSize, out int allocSize, out bool mapCycle);
        bool deferred = false;
        try
        {
            nint mapped = SDL_MapGPUTransferBuffer(Device, transfer, mapCycle);
            if (mapped == nint.Zero)
                throw new SDLError("SDL_MapGPUTransferBuffer");
            try
            {
                fixed (byte* srcPtr = rawBytes)
                {
                    Buffer.MemoryCopy(srcPtr, (void*)mapped, allocSize, rawBytes.Length);
                }
            }
            finally
            {
                SDL_UnmapGPUTransferBuffer(Device, transfer);
            }

            nint targetHandle = target.Handle;
            uint byteLength = (uint)rawBytes.Length;
            void Record(nint copy)
            {
                var source = new SDL_GPUTransferBufferLocation
                {
                    transfer_buffer = transfer,
                    offset = 0,
                };
                var region = new SDL_GPUBufferRegion
                {
                    buffer = targetHandle,
                    offset = 0,
                    size = byteLength,
                };
                SDL_UploadToGPUBuffer(copy, in source, in region, cycle);
            }

            if (EnsureBatchCopyPass() is var batchCopy && batchCopy != nint.Zero)
            {
                Record(batchCopy);
                deferred = true;
                return;
            }

            nint command = SDL_AcquireGPUCommandBuffer(Device);
            if (command == nint.Zero)
                throw new SDLError("SDL_AcquireGPUCommandBuffer");
            nint copy = SDL_BeginGPUCopyPass(command);
            if (copy == nint.Zero)
            {
                _ = SDL_SubmitGPUCommandBuffer(command);
                throw new SDLError("SDL_BeginGPUCopyPass");
            }
            Record(copy);
            SDL_EndGPUCopyPass(copy);
            if (!SDL_SubmitGPUCommandBuffer(command))
                throw new SDLError("SDL_SubmitGPUCommandBuffer");
        }
        finally
        {
            ReturnUploadTransferBuffer(transfer, allocSize, deferred);
        }
    }

    private nint EnsureBatchCopyPass()
    {
        if (_batchCopy != nint.Zero)
            return _batchCopy;
        if (_batchCommand == nint.Zero)
            return nint.Zero;
        nint copy = SDL_BeginGPUCopyPass(_batchCommand);
        if (copy == nint.Zero)
            throw new SDLError("SDL_BeginGPUCopyPass");
        _batchCopy = copy;
        return copy;
    }

    private unsafe void Upload(ReadOnlySpan<ReadOnlyMemory<byte>> chunks, Action<nint, nint, uint[]> encode)
    {
        uint[] offsets = new uint[chunks.Length];
        int total = 0;
        for (int i = 0; i < chunks.Length; i++)
        {
            offsets[i] = (uint)total;
            total = checked(total + ((chunks[i].Length + 3) & ~3));
        }

        int minSize = Math.Max(4, total);
        nint transfer = RentUploadTransferBuffer(minSize, out int allocSize, out bool mapCycle);
        bool deferred = false;
        try
        {
            nint mapped = SDL_MapGPUTransferBuffer(Device, transfer, mapCycle);
            if (mapped == nint.Zero)
                throw new SDLError("SDL_MapGPUTransferBuffer");
            try
            {
                byte* dstBase = (byte*)mapped;
                for (int i = 0; i < chunks.Length; i++)
                {
                    ReadOnlySpan<byte> span = chunks[i].Span;
                    if (span.IsEmpty)
                        continue;
                    fixed (byte* srcPtr = span)
                    {
                        Buffer.MemoryCopy(srcPtr, dstBase + offsets[i], allocSize - offsets[i], span.Length);
                    }
                }
            }
            finally
            {
                SDL_UnmapGPUTransferBuffer(Device, transfer);
            }

            if (EnsureBatchCopyPass() is var batchCopy && batchCopy != nint.Zero)
            {
                encode(batchCopy, transfer, offsets);
                deferred = true;
                return;
            }

            nint command = SDL_AcquireGPUCommandBuffer(Device);
            if (command == nint.Zero)
                throw new SDLError("SDL_AcquireGPUCommandBuffer");
            nint copy = SDL_BeginGPUCopyPass(command);
            if (copy == nint.Zero)
            {
                _ = SDL_SubmitGPUCommandBuffer(command);
                throw new SDLError("SDL_BeginGPUCopyPass");
            }
            encode(copy, transfer, offsets);
            SDL_EndGPUCopyPass(copy);
            if (!SDL_SubmitGPUCommandBuffer(command))
                throw new SDLError("SDL_SubmitGPUCommandBuffer");
        }
        finally
        {
            ReturnUploadTransferBuffer(transfer, allocSize, deferred);
        }
    }

    public void BatchingUploads(Action body) => BatchingUploads(nint.Zero, body);

    public void BatchingUploads(nint command, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        BatchingUploads<byte>(command, () =>
        {
            body();
            return 0;
        });
    }

    public TResult BatchingUploads<TResult>(Func<TResult> body) => BatchingUploads(nint.Zero, body);

    public TResult BatchingUploads<TResult>(nint command, Func<TResult> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (_batchCommand != nint.Zero)
            return body();

        bool owned = command == nint.Zero;
        if (owned)
        {
            command = SDL_AcquireGPUCommandBuffer(Device);
            if (command == nint.Zero)
                throw new SDLError("SDL_AcquireGPUCommandBuffer");
        }

        _batchCommand = command;
        try
        {
            return body();
        }
        finally
        {
            _batchCommand = nint.Zero;
            nint copy = _batchCopy;
            _batchCopy = nint.Zero;
            if (copy != nint.Zero)
                SDL_EndGPUCopyPass(copy);
            if (owned)
                _ = SDL_SubmitGPUCommandBuffer(command);
            if (_batchRentedTransfers.Count > 0)
            {
                for (int i = 0; i < _batchRentedTransfers.Count; i++)
                {
                    var item = _batchRentedTransfers[i];
                    ReturnTransferToPoolCore(item.Handle, item.Capacity);
                }
                _batchRentedTransfers.Clear();
            }
        }
    }

    public unsafe byte[] ReadPixels(GPUTexture texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        int size = checked(texture.Width * texture.Height * 4);
        if (size <= 0)
            return [];

        var info = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD,
            size = (uint)size,
        };
        nint transfer = SDL_CreateGPUTransferBuffer(Device, in info);
        if (transfer == nint.Zero)
            throw new SDLError("SDL_CreateGPUTransferBuffer");

        try
        {
            nint command = SDL_AcquireGPUCommandBuffer(Device);
            if (command == nint.Zero)
                throw new SDLError("readback");
            nint copy = SDL_BeginGPUCopyPass(command);
            if (copy == nint.Zero)
            {
                _ = SDL_SubmitGPUCommandBuffer(command);
                throw new SDLError("readback");
            }

            var region = new SDL_GPUTextureRegion
            {
                texture = texture.Handle,
                w = (uint)texture.Width,
                h = (uint)texture.Height,
                d = 1,
            };
            var destination = new SDL_GPUTextureTransferInfo
            {
                transfer_buffer = transfer,
                offset = 0,
                pixels_per_row = (uint)texture.Width,
                rows_per_layer = (uint)texture.Height,
            };
            SDL_DownloadFromGPUTexture(copy, in region, in destination);
            SDL_EndGPUCopyPass(copy);

            nint fence = SDL_SubmitGPUCommandBufferAndAcquireFence(command);
            if (fence == nint.Zero)
                throw new SDLError("SDL_SubmitGPUCommandBufferAndAcquireFence");
            nint fenceSlot = fence;
            _ = SDL_WaitForGPUFences(Device, true, &fenceSlot, 1);
            SDL_ReleaseGPUFence(Device, fence);

            nint mapped = SDL_MapGPUTransferBuffer(Device, transfer, false);
            if (mapped == nint.Zero)
                throw new SDLError("SDL_MapGPUTransferBuffer");
            try
            {
                byte[] result = new byte[size];
                Marshal.Copy(mapped, result, 0, size);
                return result;
            }
            finally
            {
                SDL_UnmapGPUTransferBuffer(Device, transfer);
            }
        }
        finally
        {
            SDL_ReleaseGPUTransferBuffer(Device, transfer);
        }
    }

    private void ReleaseNative()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        nint dev = _owner?.Handle ?? nint.Zero;
        if (dev != nint.Zero)
        {
            foreach (nint pipeline in _pipelines.Values)
                SDL_ReleaseGPUGraphicsPipeline(dev, pipeline);
            foreach (nint pipeline in _pluginPipelines.Values)
                SDL_ReleaseGPUGraphicsPipeline(dev, pipeline);
            foreach (nint pipeline in _depthCopyPipelines.Values)
                SDL_ReleaseGPUGraphicsPipeline(dev, pipeline);
            foreach (nint shader in _shaders.Values)
                SDL_ReleaseGPUShader(dev, shader);
            if (Sampler != nint.Zero)
                SDL_ReleaseGPUSampler(dev, Sampler);
            if (RoofSampler != nint.Zero)
                SDL_ReleaseGPUSampler(dev, RoofSampler);
            if (AnisoSampler != nint.Zero)
                SDL_ReleaseGPUSampler(dev, AnisoSampler);
            if (PixelSampler != nint.Zero)
                SDL_ReleaseGPUSampler(dev, PixelSampler);
            if (PixelRepeatSampler != nint.Zero)
                SDL_ReleaseGPUSampler(dev, PixelRepeatSampler);
            lock (_transferPoolLock)
            {
                foreach (var item in _uploadTransferPool)
                {
                    if (item.Handle != nint.Zero)
                        SDL_ReleaseGPUTransferBuffer(dev, item.Handle);
                }
                _uploadTransferPool.Clear();
            }
            foreach (var item in _batchRentedTransfers)
            {
                if (item.Handle != nint.Zero)
                    SDL_ReleaseGPUTransferBuffer(dev, item.Handle);
            }
            _batchRentedTransfers.Clear();
        }

        _pipelines.Clear();
        _pipelineShaderHandles.Clear();
        _pluginPipelines.Clear();
        _pluginPipelineShaderHandles.Clear();
        _depthCopyPipelines.Clear();
        _activePluginShaders.Clear();
        _shaderAssetSupport.Clear();
        _shaderFileNames.Clear();
        _shaders.Clear();
        _hotCoreShaders.Clear();
        _hotEffectShaders.Clear();
        _sharedTextures.Clear();
        Sampler = nint.Zero;
        RoofSampler = nint.Zero;
        AnisoSampler = nint.Zero;
        PixelSampler = nint.Zero;
        PixelRepeatSampler = nint.Zero;

        _owner?.ReleaseRef();
        _owner?.Dispose();
    }

    public void Dispose()
    {
        SaveRecordedPipelines();
        ReleaseNative();
        GC.SuppressFinalize(this);
    }

    ~GPUContext() => ReleaseNative();
}
