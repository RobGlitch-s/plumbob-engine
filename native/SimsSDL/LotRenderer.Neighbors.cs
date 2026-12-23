
namespace SimsSDL;

// Neighboring lots drawn around the active lot (see LotThumbnailGenerator.Neighbors).
public sealed partial class LotRenderer
{
    internal sealed record NeighborLotSprite(
        int House,
        GPUTexture Color,
        GPUTexture Depth,
        int Width,
        int Height,
        float Scale,
        float ProjectedX,
        float ProjectedY,
        float DepthNear,
        float DepthFar);

    private readonly List<NeighborLotSprite> _neighborLots = [];
    private int _neighborLotsOrientation = -1;
    private int _neighborLotsHouse = -1;

    internal int NeighborLotCount => _neighborLots.Count;

    internal void ClearNeighborLots()
    {
        foreach (var neighbor in _neighborLots)
        {
            Retire(neighbor.Color);
            Retire(neighbor.Depth);
        }

        _neighborLots.Clear();
        _neighborLotsOrientation = -1;
        _neighborLotsHouse = -1;
    }

    internal void SetNeighborLots(int house, int cameraOrientation, IReadOnlyList<SimsSDL.UI.LotThumbnailGenerator.NeighborLotImage> images)
    {
        ClearNeighborLots();
        if (images.Count == 0)
            return;

        var uploads = new List<(int Width, int Height, bool Depth8, byte[] Pixels)>(images.Count * 2);
        var mips = new bool[images.Count * 2];
        for (int i = 0; i < images.Count; i++)
        {
            uploads.Add((images[i].Width, images[i].Height, false, images[i].Rgba));
            uploads.Add((images[i].Width, images[i].Height, true, images[i].Depth));
        }

        List<GPUTexture> textures = GPU.BatchingUploads(() => GPU.UploadTextures(uploads, mips));
        for (int i = 0; i < images.Count; i++)
        {
            var image = images[i];
            _neighborLots.Add(new NeighborLotSprite(
                image.House,
                textures[i * 2],
                textures[i * 2 + 1],
                image.Width,
                image.Height,
                image.Scale,
                image.ProjectedX,
                image.ProjectedY,
                image.DepthNear,
                image.DepthFar));
        }

        _neighborLotsOrientation = cameraOrientation;
        _neighborLotsHouse = house;
    }

    // Draws one neighbor lot into the current pass. Returns false when it lies off screen.
    private bool NeighborLotScreenRect(NeighborLotSprite neighbor, LotScene scene, Vector2 origin, float scale,
        float clipLeft, float clipTop, float clipRight, float clipBottom, out Vector4 screenRect)
    {
        screenRect = default;
        if (scene.OriginX is not float sceneOriginX || scene.OriginY is not float sceneOriginY)
            return false;

        float x = neighbor.ProjectedX - sceneOriginX;
        float y = neighbor.ProjectedY - sceneOriginY;
        float size = scale / Math.Max(0.01f, neighbor.Scale);
        screenRect = new Vector4(origin.X + x * scale, origin.Y + y * scale, neighbor.Width * size, neighbor.Height * size);
        return screenRect.X + screenRect.Z >= clipLeft &&
            screenRect.Y + screenRect.W >= clipTop &&
            screenRect.X < clipRight &&
            screenRect.Y < clipBottom;
    }

    private bool DrawsNeighborLots(LotScene scene) =>
        _neighborLots.Count > 0 && _neighborLotsOrientation == (int)scene.Camera && _neighborLotsHouse == scene.House && !scene.ViewingBasement;

    // Renders the installed scene into a reused target at least minWidth x minHeight (grown in 256-pixel steps, so
    // the picture of every neighbor does not allocate a new target) and returns the target's pixels.
    internal unsafe byte[] RenderLotImpostor(int minWidth, int minHeight, Vector2 origin, float renderScale, LotZoom zoom,
        ref GPUTexture? color, ref GPUTexture? depth, out int width, out int height)
    {
        width = Math.Max(color?.Width ?? 0, (minWidth + 255) & ~255);
        height = Math.Max(color?.Height ?? 0, (minHeight + 255) & ~255);
        if (color is null || color.Width != width || color.Height != height)
        {
            color?.Dispose();
            color = GPU.MakeTexture(width, height, GPUContext.ColorFormat, SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }

        if (depth is null || depth.Width != width || depth.Height != height)
        {
            depth?.Dispose();
            depth = GPU.MakeTexture(width, height, GPUContext.DepthFormat, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }

        var canvas = new Vector2(width, height);
        nint command = SDL_AcquireGPUCommandBuffer(GPU.Device);
        if (command == nint.Zero)
        {
            throw new SDLError("SDL_AcquireGPUCommandBuffer");
        }

        var colorInfo = new SDL_GPUColorTargetInfo
        {
            texture = color.Handle,
            clear_color = new SDL_FColor { r = 0f, g = 0f, b = 0f, a = 0f },
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
        };
        var depthInfo = new SDL_GPUDepthStencilTargetInfo
        {
            texture = depth.Handle,
            clear_depth = 1f,
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_DONT_CARE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        nint pass = SDL_BeginGPURenderPass(command, &colorInfo, 1, &depthInfo);
        if (pass == 0)
        {
            throw new SDLError("SDL_BeginGPURenderPass");
        }

        try
        {
            EncodeLot(
                pass,
                command,
                canvas,
                SDL_GPU_SAMPLECOUNT_1,
                originOverride: origin,
                scaleOverride: renderScale,
                zoomOverride: zoom,
                skipRoofs: false);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        if (!SDL_SubmitGPUCommandBuffer(command))
        {
            throw new SDLError("SDL_SubmitGPUCommandBuffer");
        }

        return GPU.ReadPixels(color);
    }
}
