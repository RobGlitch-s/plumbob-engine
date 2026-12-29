using SimsSDL.Client;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private sealed class NeighborWindowLight
    {
        public required GPUTexture Color { get; init; }
        public required SimsSDL.UI.LotThumbnailGenerator.NeighborWindow Window { get; init; }
        public required (int On, int Off) Hours { get; init; }
        public int House { get; init; }
        public float Level { get; set; } = -1f;
    }

    private readonly List<NeighborWindowLight> _neighborWindows = [];
    private GPUTexture? _neighborWindowDepth;
    private ulong _neighborWindowTicks;

    internal int? NeighborMinutes { get; set; }

    // Minutes since midnight; Off runs past 1440 for lights that stay on after midnight.
    internal static (int On, int Off) NeighborRoomHours(int house, int room, int roomCount)
    {
        static uint Mix(uint value)
        {
            value = (value ^ (value >> 16)) * 0x45D9F3Bu;
            value = (value ^ (value >> 16)) * 0x45D9F3Bu;
            return value ^ (value >> 16);
        }

        uint home = Mix((uint)house * 2654435761u);
        uint own = Mix(home ^ ((uint)room + 1u) * 0x9E3779B9u);
        int bedtime = 1400 + (int)(home % 70u);
        int turn = (room + (int)(home >> 8) % roomCount) % roomCount;
        int spacing = Math.Min(45, 170 / roomCount);
        return (1110 + (int)(own % 70u), bedtime - turn * spacing - (int)((own >> 8) % 7u));
    }

    internal static bool NeighborRoomLit((int On, int Off) hours, int minutes) =>
        (minutes >= hours.On && minutes < hours.Off) || minutes + 1440 < hours.Off;

    private float NeighborNight(LotScene scene)
    {
        if (LightsNeighborLots)
            return Math.Clamp(ClientPlugins?.Blackboard.GetValueOrDefault("lighting.nightGlow") ?? 0f, 0f, 1f);
        Vector4 outside = ActiveLighting(scene)?.Outside.Multiplier ?? Vector4.One;
        return Math.Clamp((0.85f - outside.Y) / 0.35f, 0f, 1f);
    }

    private void ClearNeighborWindows()
    {
        foreach (var light in _neighborWindows)
            Retire(light.Color);
        _neighborWindows.Clear();
    }

    private void SetNeighborWindows(IReadOnlyList<SimsSDL.UI.LotThumbnailGenerator.NeighborLotImage> images)
    {
        ClearNeighborWindows();
        // Diagnostic (temporary): where each lot's picture and its lit windows stand.
        foreach (var image in images.Where(i => i.Windows.Count > 0))
        {
            float minX = image.Windows.Min(w => w.ProjectedX), minY = image.Windows.Min(w => w.ProjectedY);
            float maxX = image.Windows.Max(w => w.ProjectedX), maxY = image.Windows.Max(w => w.ProjectedY);
            AppLog.Info($"Neighbor windows: house {image.House} picture at {image.ProjectedX:0},{image.ProjectedY:0} " +
                $"size {image.Width / Math.Max(0.01f, image.Scale):0}x{image.Height / Math.Max(0.01f, image.Scale):0}, " +
                $"{image.Windows.Count} windows {minX:0},{minY:0}..{maxX:0},{maxY:0}");
        }
        var windows = images.SelectMany(image => image.Windows.Select(window => (image.House, Window: window))).ToList();
        if (windows.Count == 0)
            return;
        _neighborWindowDepth ??= GPU.UploadDataTexture(1, 1, new byte[4], SDL_GPU_TEXTUREFORMAT_R32_FLOAT);
        var textures = GPU.BatchingUploads(() =>
            GPU.UploadTextures(windows.Select(w => (w.Window.Width, w.Window.Height, false, w.Window.Rgba)).ToList()));
        for (int i = 0; i < windows.Count; i++)
        {
            _neighborWindows.Add(new NeighborWindowLight
            {
                Color = textures[i],
                Window = windows[i].Window,
                Hours = NeighborRoomHours(windows[i].House, windows[i].Window.Room, windows[i].Window.RoomCount),
                House = windows[i].House,
            });
        }
    }

    private bool DrawsNeighborWindows(LotScene scene) =>
        _neighborWindows.Count > 0 && DrawsNeighborLots(scene) && NeighborNight(scene) > 0f;

    private unsafe void EncodeNeighborWindows(nint pass, nint command, SimsSDL.Core.SceneViewport viewport, Vector2 canvas, int sampleCount)
    {
        if (pass == 0 || Scene is not { } scene || !DrawsNeighborWindows(scene) || NeighborMinutes is not int minutes ||
            _neighborWindowDepth is not { } depth)
            return;

        ulong now = SDL_GetTicks();
        float step = Math.Clamp((now - _neighborWindowTicks) / 350f, 0f, 1f);
        _neighborWindowTicks = now;
        float night = NeighborNight(scene);
        nint pipeline = GPU.Pipeline(GPUContext.Program.SpriteDepth, GPUContext.DepthMode.MeshEdge, sampleCount);
        if (pipeline == 0)
            return;
        var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
        SDL_SetGPUScissor(pass, in scissor);
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
        foreach (var light in _neighborWindows)
        {
            if (_hiddenNeighborHouses.Contains(light.House)) continue;
            float target = NeighborRoomLit(light.Hours, minutes) ? 1f : 0f;
            light.Level = light.Level < 0f ? target : light.Level + Math.Clamp(target - light.Level, -step, step);
            float level = light.Level * night;
            if (level <= 0.004f)
                continue;
            var window = light.Window;
            float size = viewport.Scale / window.Scale;
            var rect = new Vector4(
                viewport.Origin.X + (window.ProjectedX - (scene.OriginX ?? 0f)) * viewport.Scale,
                viewport.Origin.Y + (window.ProjectedY - (scene.OriginY ?? 0f)) * viewport.Scale,
                window.Width * size, window.Height * size);
            if (rect.X + rect.Z < 0f || rect.Y + rect.W < 0f || rect.X >= canvas.X || rect.Y >= canvas.Y)
                continue;
            bindings[0] = new SDL_GPUTextureSamplerBinding { texture = light.Color.Handle, sampler = size < 0.99f ? GPU.AnisoSampler : GPU.Sampler };
            bindings[1] = new SDL_GPUTextureSamplerBinding { texture = depth.Handle, sampler = GPU.PixelSampler };
            SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
            var quad = new Quad(rect, canvas)
            {
                DepthInterval = new Vector4(window.Depth, window.Depth, 1.985f, AntiAliasedSprites ? 2f : -1f),
                Tint = new Vector4(level),
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
        }
    }
}
