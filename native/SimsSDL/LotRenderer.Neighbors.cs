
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
    private Core.LotSurroundings.NeighborGround[] _neighborGround = [];
    private int _neighborLotsOrientation = -1;
    private int _neighborLotsHouse = -1;
    private int _neighborLotsGeneration;
    private int _sceneryProjNeighbors = -1;

    internal int NeighborLotCount => _neighborLots.Count;

    // The view the neighbors were last drawn in, for picking the lots nearest the camera (high-detail lots).
    private Vector2 _neighborCanvas;
    private Vector2 _neighborViewOrigin;
    internal float NeighborViewScale { get; private set; }

    // Open World: neighbor lots loaded for real are drawn by the scene itself, not by their picture.
    private readonly HashSet<int> _hiddenNeighborHouses = [];

    internal void SetHiddenNeighborHouses(IEnumerable<int> houses)
    {
        _hiddenNeighborHouses.Clear();
        _hiddenNeighborHouses.UnionWith(houses);
    }

    // The town tile (scene tiles, ground level) in the middle of the screen, while the neighbor lots are drawn.
    internal Vector2? ViewCenterTile()
    {
        if (Scene is not { } scene || NeighborViewScale <= 0f || scene.OriginX is not float ox || scene.OriginY is not float oy ||
            scene.LotWidth is not int w || scene.LotHeight is not int h || !DrawsNeighborLots(scene))
            return null;
        Vector2 at = (_neighborCanvas / 2f - _neighborViewOrigin) / NeighborViewScale + new Vector2(ox, oy);
        float px = at.X - 34f, py = at.Y - 158f;
        var camera = new Vector2((px / 32f + py / 16f) * 0.5f, (py / 16f - px / 32f) * 0.5f);
        return scene.Camera.LotPoint(camera, new Vector2(w, h));
    }

    /// <summary>
    /// The neighbor lots on screen, nearest the middle of the screen first (at most <paramref name="count"/>).
    /// </summary>
    internal IReadOnlyList<int> NeighborHousesNearView(int count)
    {
        if (count <= 0 || NeighborViewScale <= 0f || Scene is not { } scene || !DrawsNeighborLots(scene))
            return [];
        Vector2 center = _neighborCanvas / 2f;
        var near = new List<(int House, float Distance)>();
        foreach (var neighbor in _neighborLots)
        {
            if (!NeighborLotScreenRect(neighbor, scene, _neighborViewOrigin, NeighborViewScale, 0f, 0f,
                    _neighborCanvas.X, _neighborCanvas.Y, out Vector4 rect))
                continue;
            float dx = MathF.Max(0f, MathF.Max(rect.X - center.X, center.X - (rect.X + rect.Z)));
            float dy = MathF.Max(0f, MathF.Max(rect.Y - center.Y, center.Y - (rect.Y + rect.W)));
            near.Add((neighbor.House, dx * dx + dy * dy));
        }
        return near.OrderBy(n => n.Distance).Take(count).Select(n => n.House).ToList();
    }

    internal float? NeighborLotScale(int house) =>
        _neighborLots.FirstOrDefault(n => n.House == house) is { } sprite ? sprite.Scale : null;

    /// <summary>Swaps the picture of one neighbor lot (a sharper one near the camera, or back to the usual one).</summary>
    internal void ReplaceNeighborLot(SimsSDL.UI.LotThumbnailGenerator.NeighborLotImage image)
    {
        int index = _neighborLots.FindIndex(n => n.House == image.House);
        if (index < 0)
            return;
        var old = _neighborLots[index];
        var uploads = new List<(int Width, int Height, bool Depth8, byte[] Pixels)> { (image.Width, image.Height, false, image.Rgba) };
        List<GPUTexture> textures = GPU.BatchingUploads(() => GPU.UploadTextures(uploads, new bool[1]));
        _neighborLots[index] = new NeighborLotSprite(
            image.House,
            textures[0],
            GPU.UploadDataTexture(image.Width, image.Height, image.Depth, SDL_GPU_TEXTUREFORMAT_R32_FLOAT),
            image.Width,
            image.Height,
            image.Scale,
            image.ProjectedX,
            image.ProjectedY,
            image.DepthNear,
            image.DepthFar);
        Retire(old.Color);
        Retire(old.Depth);
    }

    // Open World: a neighbor open beside the active lot is drawn from its live scene by another renderer straight
    // into new textures (RenderLotLayer); they take the place of that lot's picture, and the old ones are retired.
    internal void ReplaceNeighborLotTextures(int house, GPUTexture color, GPUTexture depth, int width, int height, float scale,
        float projectedX, float projectedY, float depthNear, float depthFar)
    {
        int index = _neighborLots.FindIndex(n => n.House == house);
        if (index < 0)
        {
            Retire(color);
            Retire(depth);
            return;
        }
        var old = _neighborLots[index];
        _neighborLots[index] = new NeighborLotSprite(house, color, depth, width, height, scale, projectedX, projectedY, depthNear, depthFar);
        Retire(old.Color);
        Retire(old.Depth);
    }

    // Renders the installed scene into new color and depth textures (no read back): the live layer of an open
    // neighbor. Depth is the scene's own depth (0 near, 1 cleared).
    internal unsafe void RenderLotLayer(int minWidth, int minHeight, Vector2 origin, float renderScale, LotZoom zoom,
        out GPUTexture color, out GPUTexture depth)
    {
        int width = (minWidth + 255) & ~255;
        int height = (minHeight + 255) & ~255;
        color = GPU.MakeTexture(width, height, GPUContext.ColorFormat, SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        depth = GPU.MakeTexture(width, height, GPUContext.DepthFormat, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        var canvas = new Vector2(width, height);
        nint command = SDL_AcquireGPUCommandBuffer(GPU.Device);
        if (command == nint.Zero)
            throw new SDLError("SDL_AcquireGPUCommandBuffer");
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
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        nint pass = SDL_BeginGPURenderPass(command, &colorInfo, 1, &depthInfo);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");
        try
        {
            EncodeLot(pass, command, canvas, SDL_GPU_SAMPLECOUNT_1, originOverride: origin, scaleOverride: renderScale,
                zoomOverride: zoom, skipRoofs: false);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
        // The lot pass draws floors without writing depth (the main view restores it later for its own passes).
        // A layer composited by depth needs it now, or its floors read as empty and the grass covers them.
        // The lot pass draws the ground floors flat, with no depth. A depth-only pass of the same lot (the one the
        // shadows use) writes them, so the layer's floors are not taken for empty when it is laid over the town.
        colorInfo.load_op = SDL_GPU_LOADOP_LOAD;
        depthInfo.load_op = SDL_GPU_LOADOP_LOAD;
        nint depthPass = SDL_BeginGPURenderPass(command, &colorInfo, 1, &depthInfo);
        if (depthPass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");
        try
        {
            EncodeLot(depthPass, command, canvas, SDL_GPU_SAMPLECOUNT_1, originOverride: origin, scaleOverride: renderScale,
                zoomOverride: zoom, skipRoofs: false, shadowDepthOnly: true);
        }
        finally
        {
            SDL_EndGPURenderPass(depthPass);
        }
        if (!s_loggedLayerFloors)
        {
            s_loggedLayerFloors = true;
            SimsSDL.Client.AppLog.Info($"Open World: layer floors for depth: {(_floorDepth is { } f ? f.Slice.VertexCount / 6 + " tiles" : "none")}");
        }
        if (!SDL_SubmitGPUCommandBuffer(command))
            throw new SDLError("SDL_SubmitGPUCommandBuffer");
    }

    // Draws the floors into a layer's depth, nearer than anything only where nothing stands on them.
    private unsafe void WriteFloorDepth(nint command, GPUTexture depth, Vector2 origin, float scale, Vector2 canvas)
    {
        if (_floorDepth is not { } floor || floor.Slice.Buffer.Handle == 0)
            return;
        nint pipeline = GPU.Pipeline(GPUContext.Program.FloorDepthWrite, GPUContext.DepthMode.Mesh);
        if (pipeline == 0)
            return;
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = depth.Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        nint pass = SDL_BeginGPURenderPass(command, null, 0, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");
        try
        {
            SDL_BindGPUGraphicsPipeline(pass, pipeline);
            nint buffer = floor.Slice.Buffer.Handle;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &buffer, 1);
            var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
            {
                DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(floor.Slice.FirstVertex), 0f, 0f, 0f),
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, floor.Slice.VertexCount, 1, 0, 0);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
    }

    private static bool s_loggedLayerFloors;

    internal void ClearNeighborLots()
    {
        foreach (var neighbor in _neighborLots)
        {
            Retire(neighbor.Color);
            Retire(neighbor.Depth);
        }

        if (_neighborGround.Length > 0)
        {
            _neighborGround = [];
            _surroundingsMargin = 0;
        }
        _neighborLots.Clear();
        ClearNeighborWindows();
        _neighborLotsOrientation = -1;
        _neighborLotsHouse = -1;
        _neighborLotsGeneration++;
    }

    internal void SetNeighborLots(int house, int cameraOrientation, IReadOnlyList<SimsSDL.UI.LotThumbnailGenerator.NeighborLotImage> images)
    {
        ClearNeighborLots();
        if (images.Count == 0)
            return;

        var uploads = new List<(int Width, int Height, bool Depth8, byte[] Pixels)>(images.Count);
        var mips = new bool[images.Count];
        for (int i = 0; i < images.Count; i++)
        {
            uploads.Add((images[i].Width, images[i].Height, false, images[i].Rgba));
        }

        List<GPUTexture> textures = GPU.BatchingUploads(() => GPU.UploadTextures(uploads, mips));
        for (int i = 0; i < images.Count; i++)
        {
            var image = images[i];
            _neighborLots.Add(new NeighborLotSprite(
                image.House,
                textures[i],
                GPU.UploadDataTexture(image.Width, image.Height, image.Depth, SDL_GPU_TEXTUREFORMAT_R32_FLOAT),
                image.Width,
                image.Height,
                image.Scale,
                image.ProjectedX,
                image.ProjectedY,
                image.DepthNear,
                image.DepthFar));
        }

        _neighborGround = images.Select(i => i.Ground).OfType<Core.LotSurroundings.NeighborGround>().ToArray();
        if (_neighborGround.Length > 0)
            _surroundingsMargin = 0;
        SetNeighborWindows(images);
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

    private unsafe void EncodeNeighborLots(nint pass, nint command, SimsSDL.Core.SceneViewport viewport, Vector2 canvas, int sampleCount)
    {
        if (pass == 0 || Scene is not { } scene || !DrawsNeighborLots(scene))
            return;

        _neighborCanvas = canvas;
        _neighborViewOrigin = viewport.Origin;
        NeighborViewScale = viewport.Scale;
        var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
        SDL_SetGPUScissor(pass, in scissor);
        Vector4 tint = EffectiveOutsideTint(ActiveLighting(scene));
        float scale = viewport.Scale;
        float coreCutoff = scale < 0.14f ? 0.45f : 0.985f;
        foreach (var neighbor in _neighborLots)
        {
            if (_hiddenNeighborHouses.Contains(neighbor.House)) continue;
            if (!NeighborLotScreenRect(neighbor, scene, viewport.Origin, scale, 0f, 0f, canvas.X, canvas.Y, out Vector4 rect))
                continue;

            bool minified = scale / Math.Max(0.01f, neighbor.Scale) < 0.99f;
            nint sampler = AntiAliasedSprites ? (minified ? GPU.AnisoSampler : GPU.Sampler) : GPU.PixelSampler;

            void DrawPass(GPUContext.DepthMode mode, Vector4 interval)
            {
                nint pipeline = GPU.Pipeline(GPUContext.Program.SpriteDepth, mode, sampleCount);
                if (pipeline == 0)
                    return;
                SDL_BindGPUGraphicsPipeline(pass, pipeline);
                SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
                bindings[0] = new SDL_GPUTextureSamplerBinding { texture = neighbor.Color.Handle, sampler = sampler };
                bindings[1] = new SDL_GPUTextureSamplerBinding { texture = neighbor.Depth.Handle, sampler = GPU.PixelSampler };
                SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
                var quad = new Quad(rect, canvas)
                {
                    DepthInterval = interval,
                    Tint = tint,
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
            }

            DrawPass(GPUContext.DepthMode.Mesh, new Vector4(neighbor.DepthNear, neighbor.DepthFar, coreCutoff, SpriteCoreModeFlag));
            if (scale >= 0.14f)
            {
                DrawPass(GPUContext.DepthMode.Mesh, new Vector4(neighbor.DepthNear, neighbor.DepthFar, -0.985f, SpriteFringeModeFlag));
                DrawPass(GPUContext.DepthMode.MeshEdge, new Vector4(neighbor.DepthNear, neighbor.DepthFar, 1.985f, SpriteFringeModeFlag));
            }
        }
    }

    private bool LightsNeighborLots => HasActiveRenderPasses && SuppressVanillaLightingActive;

    internal bool NeighborLotsCastLiveShadows =>
        LightsNeighborLots && ShadowsEnabled && ClientPlugins?.Blackboard is { } values &&
        values.TryGetValue("lighting.shadows", out float strength) && strength > 0.01f;

    private void AddNeighborLotBounds(LotScene scene, ref float minX, ref float minY, ref float maxX, ref float maxY)
    {
        if (!DrawsNeighborLots(scene))
            return;
        foreach (var neighbor in _neighborLots)
        {
            if (_hiddenNeighborHouses.Contains(neighbor.House)) continue;
            float x = neighbor.ProjectedX - (scene.OriginX ?? 0f);
            float y = neighbor.ProjectedY - (scene.OriginY ?? 0f);
            minX = MathF.Min(minX, x);
            minY = MathF.Min(minY, y);
            maxX = MathF.Max(maxX, x + neighbor.Width / neighbor.Scale);
            maxY = MathF.Max(maxY, y + neighbor.Height / neighbor.Scale);
        }
    }

    private void AddNeighborLotShadowCasters(LotScene scene, SimsSDL.Core.SceneViewport viewport, Vector2 canvas,
        List<(nint T0, nint T1, SpriteBatchVertex Vertex)> entries)
    {
        if (!DrawsNeighborLots(scene))
            return;
        foreach (var neighbor in _neighborLots)
        {
            if (_hiddenNeighborHouses.Contains(neighbor.House)) continue;
            if (!NeighborLotScreenRect(neighbor, scene, viewport.Origin, viewport.Scale, 0f, 0f, canvas.X, canvas.Y, out Vector4 rect))
                continue;
            entries.Add((neighbor.Color.Handle, neighbor.Depth.Handle, new SpriteBatchVertex(
                rect, new Vector4(neighbor.DepthNear, neighbor.DepthFar, 0f, 0f), Vector4.One, 0f, -1f, 0.15f, 1f)));
        }
    }

    // Renders the installed scene into a reused target at least minWidth x minHeight (grown in 256-pixel steps, so
    // the picture of every neighbor does not allocate a new target) and returns the target's pixels.
    internal unsafe byte[] RenderLotImpostor(int minWidth, int minHeight, Vector2 origin, float renderScale, LotZoom zoom,
        ref GPUTexture? color, ref GPUTexture? depth, out int width, out int height, out byte[] depthPixels,
        byte[]? reusePixels = null, bool readDepth = true)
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
            store_op = SDL_GPU_STOREOP_STORE,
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

        depthPixels = readDepth ? GPU.ReadPixels(depth) : [];
        return GPU.ReadPixels(color, reusePixels);
    }
}
