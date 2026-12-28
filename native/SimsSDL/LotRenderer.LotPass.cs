using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SimsSDL.UI;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private double _breezeSeconds;
    private float _breezeSample;
    private float _breezeStrength;
    private float _breezeDirection;

    internal void AdvanceFoliage(double delta)
    {
        if (!LiveMode || !PluginEffectsActive || AmbientDebug != 0 || ClientPlugins?.Blackboard is not { } sky ||
            !sky.TryGetValue("sky.windX", out float x) || !sky.TryGetValue("sky.windY", out float y) ||
            (sky.GetValueOrDefault("lighting.active") > 0.5f && sky.GetValueOrDefault("lighting.atmosphere") < 0.5f))
        {
            _breezeStrength = 0f;
            return;
        }
        if (!AmbientPaused && Speed > 0)
            _breezeSeconds = (_breezeSeconds + Math.Clamp(delta, 0.0, 0.05)) % 3600.0;
        float sample = (float)(Math.Floor(_breezeSeconds * 30) / 30);
        if (sample == _breezeSample && _breezeStrength > 0f) return;
        _breezeSample = sample;
        float rain = sky.GetValueOrDefault("sky.precipitation");
        float storm = sky.GetValueOrDefault("sky.thunder");
        _breezeStrength = Math.Clamp(MathF.Sqrt(x * x + y * y) * 0.028f + rain * 0.018f + storm * 0.007f, 0f, 0.038f);
        _breezeDirection = Scene?.CameraOrientation switch
        {
            1 => -y - x,
            2 => y - x,
            3 => y + x,
            _ => x - y,
        };
    }

    internal static float FoliageSlope(float seconds, float phase, float strength, float direction)
    {
        float gust = 0.64f + 0.36f * MathF.Sin(0.65f * seconds - phase * 0.53f);
        float sway = MathF.Sin(1.95f * seconds - phase);
        float flutter = MathF.Sin(4.5f * seconds - phase * 2.73f);
        return strength * gust * (0.75f * sway + 0.19f * flutter + 0.5f * Math.Clamp(direction, -1f, 1f));
    }

    private Vector4 SpritePlacement(LotScene.Sprite sprite, Vector4 rect, Vector2 origin, float scale,
        bool bend, out Vector4 bounds, out float slope)
    {
        var screen = new Vector4(origin.X + rect.X * scale, origin.Y + rect.Y * scale, rect.Z * scale, rect.W * scale);
        bounds = new Vector4(rect.X, rect.Y, rect.X + rect.Z, rect.Y + rect.W);
        slope = 0f;
        if (!bend || sprite.Foliage is not { } plant || _breezeStrength <= 0f) return screen;
        float raw = FoliageSlope(TimeOverrideSeconds ?? _breezeSample, plant.Phase, _breezeStrength, _breezeDirection);
        float steps = 512f * scale;
        slope = MathF.Round(raw * steps) / steps;
        float rootY = plant.RootY - (rect.Y - sprite.Y);
        screen.X += (rootY * scale - screen.W) * slope;
        bounds = FoliageBounds(rect, rootY, slope);
        return screen;
    }

    // All three sprite vertex layouts carry the shear in the negative alpha range of opaque foliage.
    private static Vector4 SpriteTint(Vector4 tint, float slope) => slope == 0f ? tint : tint with { W = slope - 1f };

    internal static Vector4 FoliageBounds(Vector4 rect, float rootY, float slope)
    {
        float top = rootY * slope;
        float bottom = (rootY - rect.W) * slope;
        return new Vector4(rect.X + MathF.Min(0f, MathF.Min(top, bottom)), rect.Y,
            rect.X + rect.Z + MathF.Max(0f, MathF.Max(top, bottom)), rect.Y + rect.W);
    }

    private unsafe void EncodeCensorRects(
        IReadOnlyList<LotScene.CensorRect> censors,
        nint command,
        GPUTexture color,
        GPUTexture depth,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas)
    {
        GPUTexture source = SurfaceTexture(color.Width, color.Height);
        nint copy = SDL_BeginGPUCopyPass(command);
        if (copy == 0)
        {
            throw new SDLError("SDL_BeginGPUCopyPass");
        }

        try
        {
            var from = new SDL_GPUTextureLocation { texture = color.Handle };
            var to = new SDL_GPUTextureLocation { texture = source.Handle };
            SDL_CopyGPUTextureToTexture(copy, in from, in to, (uint)color.Width, (uint)color.Height, 1, false);
        }
        finally
        {
            SDL_EndGPUCopyPass(copy);
        }

        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = color.Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
        };

        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, null);
        if (pass == 0)
        {
            throw new SDLError("SDL_BeginGPURenderPass");
        }

        try
        {
            var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
            SDL_SetGPUScissor(pass, in scissor);
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.Censor, GPUContext.DepthMode.Flat));

            SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
            bindings[0] = new SDL_GPUTextureSamplerBinding { texture = source.Handle, sampler = GPU.PixelSampler };
            bindings[1] = new SDL_GPUTextureSamplerBinding { texture = depth.Handle, sampler = GPU.PixelSampler };
            SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);

            float blockSize = MathF.Max(2f, MathF.Round(4f * viewport.Scale, MidpointRounding.AwayFromZero));
            foreach (LotScene.CensorRect censor in censors)
            {
                float rx = viewport.Origin.X + censor.X * viewport.Scale;
                float ry = viewport.Origin.Y + censor.Y * viewport.Scale;
                float rw = censor.Width * viewport.Scale;
                float rh = censor.Height * viewport.Scale;
                if (rx + rw < 0f || ry + rh < 0f || rx >= canvas.X || ry >= canvas.Y)
                {
                    continue;
                }

                var quad = new Quad(new Vector4(rx, ry, rw, rh), canvas)
                {
                    DepthInterval = new Vector4(censor.Depth, blockSize, 0f, 0f),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
            }
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
    }

    private unsafe void EncodePreview(PreviewMeshes preview, int key, Vector4 rect, nint pass, nint command, Vector2 canvas, int sampleCount = SDL_GPU_SAMPLECOUNT_1)
    {
        if (rect.Z <= 0f || rect.W <= 0f)
        {
            return;
        }

        var scissor = new SDL_Rect
        {
            x = (int)MathF.Max(0f, rect.X),
            y = (int)MathF.Max(0f, rect.Y),
            w = (int)rect.Z,
            h = (int)rect.W,
        };
        SDL_SetGPUScissor(pass, in scissor);
        SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.Avatar, GPUContext.DepthMode.Mesh, sampleCount));

        Vector4 drawRect;
        float turntableYaw = 0f;
        if (preview.Buffers.Count > 1)
        {
            float widthSpan = key == 0 && _previewTurntableActive && preview.MaxTurntableSpan > 0f
                ? preview.MaxTurntableSpan
                : (float)preview.Bounds.Width;
            float scale = MathF.Min(rect.Z / MathF.Max(widthSpan, 0.001f), rect.W);
            drawRect = new Vector4(rect.X + rect.Z * 0.5f - scale * 0.5f, rect.Y + rect.W - scale, scale, scale);
            if (key == 0 && _previewTurntableActive)
            {
                turntableYaw = PreviewTurntableYaw;
            }
        }
        else
        {
            drawRect = rect;
        }

        for (int index = 0; index < preview.Buffers.Count; index++)
        {
            if (preview.Buffers[index] is not { } buffer || buffer.Handle == nint.Zero || preview.Textures[index].Handle == nint.Zero)
            {
                continue;
            }

            var binding = new SDL_GPUTextureSamplerBinding
            {
                texture = preview.Textures[index].Handle,
                sampler = GPU.AnisoSampler,
            };
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
            nint handle = buffer.Handle;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);

            var transform = new Quad(drawRect, canvas)
            {
                DepthInterval = new Vector4(0f, turntableYaw, 0f, 0f),
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, (uint)preview.VertexCounts[index], 1, 0, 0);
        }
    }

    private GPUBuffer? PrepareOverlayBatch(nint command, int split)
    {
        _overlayBatchScratch.Clear();
        _overlayRunsScratch.Clear();
        if (Overlay.Count == 0)
            return null;

        ReadOnlySpan<UIDraw> span = CollectionsMarshal.AsSpan(Overlay);
        void CollectPhase(ReadOnlySpan<UIDraw> slice, int phase)
        {
            nint currentTex = 0;
            uint runStart = 0;
            uint runCount = 0;
            for (int i = 0; i < slice.Length; i++)
            {
                UIDraw item = slice[i];
                if (!_uiTextures.TryGetValue(item.Texture, out var entry) || entry.Texture.Handle == nint.Zero)
                    continue;
                nint texHandle = entry.Texture.Handle;
                uint instIdx = (uint)_overlayBatchScratch.Count;
                _overlayBatchScratch.Add(new SpriteBatchVertex(
                    item.Rect,
                    item.UV,
                    new Vector4(item.Opacity),
                    flip: 0f,
                    opacity: item.Opacity,
                    uiThreshold: 1f,
                    antiAlias: 1f));
                if (texHandle == currentTex && runCount > 0)
                {
                    runCount++;
                }
                else
                {
                    if (runCount > 0)
                        _overlayRunsScratch.Add((phase, currentTex, runStart, runCount));
                    currentTex = texHandle;
                    runStart = instIdx;
                    runCount = 1;
                }
            }
            if (runCount > 0)
                _overlayRunsScratch.Add((phase, currentTex, runStart, runCount));
        }

        CollectPhase(span[..split], 0);
        if (split < span.Length)
            CollectPhase(span[split..], 1);
        if (_overlayBatchScratch.Count == 0)
            return null;

        int slot = _overlayBatchRingSlot;
        _overlayBatchRingSlot = (slot + 1) & 3;
        GPUBuffer? buf = _overlayBatchRing[slot];
        int needed = _overlayBatchScratch.Count;
        if (buf is null || buf.Count < needed)
        {
            Retire(buf);
            int cap = Math.Max(256, (int)BitOperations.RoundUpToPowerOf2((uint)needed));
            buf = GPU.MakeStorageBufferCapacity<SpriteBatchVertex>(cap);
            _overlayBatchRing[slot] = buf;
        }

        GPU.BatchingUploads(command, () =>
        {
            GPU.UploadIntoBuffer<SpriteBatchVertex>(buf, CollectionsMarshal.AsSpan(_overlayBatchScratch));
        });
        return buf;
    }

    private unsafe void EncodeOverlayRuns(
        int phase,
        GPUBuffer? batchBuffer,
        nint pass,
        nint command,
        Vector2 canvas,
        int sampleCount = SDL_GPU_SAMPLECOUNT_1)
    {
        if (batchBuffer is null || batchBuffer.Handle == nint.Zero || _overlayRunsScratch.Count == 0)
            return;

        bool boundState = false;
        nint overlaySampler = GPU.AnisoSampler;
        for (int i = 0; i < _overlayRunsScratch.Count; i++)
        {
            var run = _overlayRunsScratch[i];
            if (run.Phase != phase)
                continue;
            if (!boundState)
            {
                var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
                SDL_SetGPUScissor(pass, in scissor);
                SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.SpriteBatch, GPUContext.DepthMode.Flat, sampleCount));
                nint bufHandle = batchBuffer.Handle;
                SDL_BindGPUVertexStorageBuffers(pass, 0, &bufHandle, 1);
                boundState = true;
            }

            var binding = new SDL_GPUTextureSamplerBinding { texture = run.Texture, sampler = overlaySampler };
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);

            var quad = new Quad(Vector4.Zero, canvas)
            {
                DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(run.FirstInstance), 0f, 0f, 0f),
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, 6u * run.InstanceCount, 1, 0, 0);
        }
    }

    private static SDL_Rect? ComputeCensorScissor(
        IReadOnlyList<LotScene.CensorRect> censors,
        SimsSDL.Core.SceneViewport viewport,
        int maxWidth,
        int maxHeight)
    {
        float blockSize = MathF.Max(2f, MathF.Round(4f * viewport.Scale, MidpointRounding.AwayFromZero));
        int pad = (int)MathF.Ceiling(blockSize) + 2;
        int minX = maxWidth;
        int minY = maxHeight;
        int maxX = 0;
        int maxY = 0;
        foreach (LotScene.CensorRect censor in censors)
        {
            int x0 = (int)MathF.Floor(viewport.Origin.X + censor.X * viewport.Scale) - pad;
            int y0 = (int)MathF.Floor(viewport.Origin.Y + censor.Y * viewport.Scale) - pad;
            int x1 = (int)MathF.Ceiling(viewport.Origin.X + (censor.X + censor.Width) * viewport.Scale) + pad;
            int y1 = (int)MathF.Ceiling(viewport.Origin.Y + (censor.Y + censor.Height) * viewport.Scale) + pad;
            if (x1 <= 0 || y1 <= 0 || x0 >= maxWidth || y0 >= maxHeight) continue;
            minX = Math.Min(minX, Math.Max(0, x0));
            minY = Math.Min(minY, Math.Max(0, y0));
            maxX = Math.Max(maxX, Math.Min(maxWidth, x1));
            maxY = Math.Max(maxY, Math.Min(maxHeight, y1));
        }

        return maxX > minX && maxY > minY
            ? new SDL_Rect { x = minX, y = minY, w = maxX - minX, h = maxY - minY }
            : null;
    }

    private static bool IsTranslucentAvatarMesh(LotScene.Mesh mesh) =>
        mesh.ObjectID > 0 && mesh.Unlit != true && mesh.Roof is null &&
        mesh.Tint is { Count: 4 } tint && tint[3] < 0.999f;

    private static float SrgbChannelToLinear(float c)
    {
        c = Math.Clamp(c, 0f, 1f);
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }

    private bool HasTranslucentAvatars()
    {
        if (Scene?.Meshes is not { Count: > 0 } meshes)
        {
            return false;
        }

        for (int i = 0; i < meshes.Count; i++)
        {
            if (IsTranslucentAvatarMesh(meshes[i]))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasOpaqueIndicatorMeshes()
    {
        if (Scene?.Meshes is not { Count: > 0 } meshes)
            return false;
        for (int i = 0; i < meshes.Count; i++)
        {
            if (meshes[i].Indicator == true && !IsTranslucentAvatarMesh(meshes[i]))
                return true;
        }
        return false;
    }

    private unsafe void EncodeTranslucentAvatars(nint pass, nint command, Vector2 canvas, int sampleCount = SDL_GPU_SAMPLECOUNT_1, SDL_Rect? clipScissor = null)
    {
        if (Scene is not { Meshes.Count: > 0 } scene || Viewport(canvas) is not { } viewport || !HasTranslucentAvatars())
        {
            return;
        }

        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        LotZoom zoom = EffectiveVisualZoom;

        var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
        if (clipScissor is { } clip)
        {
            int left = Math.Max(scissor.x, clip.x);
            int top = Math.Max(scissor.y, clip.y);
            int right = Math.Min(scissor.x + scissor.w, clip.x + clip.w);
            int bottom = Math.Min(scissor.y + scissor.h, clip.y + clip.h);
            scissor = new SDL_Rect { x = left, y = top, w = Math.Max(0, right - left), h = Math.Max(0, bottom - top) };
            if (scissor.w == 0 || scissor.h == 0)
            {
                return;
            }
        }

        float clipLeft = scissor.x;
        float clipTop = scissor.y;
        float clipRight = scissor.x + scissor.w;
        float clipBottom = scissor.y + scissor.h;
        SDL_SetGPUScissor(pass, in scissor);

        var groups = new List<(int ObjectId, List<int> MeshIndices)>();
        var groupIndexByObject = new Dictionary<int, int>();
        for (int i = 0; i < _drawItems.Count; i++)
        {
            SceneDrawItem item = _drawItems[i];
            if (item.IsSprite)
            {
                continue;
            }

            int index = item.Index;
            if (index >= scene.Meshes.Count || index >= _meshSlices.Count || _meshSlices[index] is null)
            {
                continue;
            }

            LotScene.Mesh mesh = scene.Meshes[index];
            if (!IsTranslucentAvatarMesh(mesh))
            {
                continue;
            }

            if (index < _meshBounds.Length)
            {
                Vector4 b = _meshBounds[index];
                if (origin.X + b.Z * scale < clipLeft ||
                    origin.Y + b.W * scale < clipTop ||
                    origin.X + b.X * scale >= clipRight ||
                    origin.Y + b.Y * scale >= clipBottom)
                {
                    continue;
                }
            }

            if (!groupIndexByObject.TryGetValue(mesh.ObjectID, out int groupIdx))
            {
                groupIdx = groups.Count;
                groupIndexByObject[mesh.ObjectID] = groupIdx;
                groups.Add((mesh.ObjectID, []));
            }

            groups[groupIdx].MeshIndices.Add(index);
        }

        if (groups.Count == 0)
        {
            return;
        }

        nint prepassPipeline = GPU.Pipeline(GPUContext.Program.Avatar, GPUContext.DepthMode.MeshDepthPrepass, sampleCount);
        nint colorPipeline = GPU.Pipeline(GPUContext.Program.Avatar, GPUContext.DepthMode.MeshEqual, sampleCount);

        void DrawGhostSlices(List<int> meshIndices, bool colorSubpass)
        {
            nint currentVertexBuffer = 0;
            nint currentTexHandle = 0;
            for (int k = 0; k < meshIndices.Count; k++)
            {
                int index = meshIndices[k];
                LotScene.Mesh mesh = scene.Meshes[index];
                MeshSlice slice = _meshSlices[index]!.Value;
                if (slice.Buffer.Handle == nint.Zero)
                {
                    continue;
                }
                int meshTexIdx = mesh.TextureFor(zoom);
                if ((uint)meshTexIdx >= (uint)_sceneTextures.Count)
                {
                    continue;
                }
                GPUTexture tex = _sceneTextures[meshTexIdx];
                if (tex.Handle == nint.Zero)
                {
                    continue;
                }
                if (tex.Handle != currentTexHandle)
                {
                    currentTexHandle = tex.Handle;
                    var binding = new SDL_GPUTextureSamplerBinding { texture = tex.Handle, sampler = GPU.AnisoSampler };
                    SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
                }

                if (slice.Buffer.Handle != currentVertexBuffer)
                {
                    currentVertexBuffer = slice.Buffer.Handle;
                    nint handle = slice.Buffer.Handle;
                    SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
                }

                Vector4 tint = Vector4.One;
                if (colorSubpass && mesh.Tint is { Count: 4 } meshTint)
                {
                    float alpha = MathF.Pow(Math.Clamp(meshTint[3], 0f, 1f), 1.6f);
                    tint = new Vector4(
                        SrgbChannelToLinear(MathF.Min(1f, meshTint[0] * 1.5f)),
                        SrgbChannelToLinear(meshTint[1]),
                        SrgbChannelToLinear(MathF.Min(1f, meshTint[2] * 1.06f)),
                        alpha);
                }

                var quad = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
                {
                    Tint = tint,
                    UvRect = new Vector4(1f, 0f, 1f, 1f),
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(slice.FirstVertex), 0f, 0f, 0f),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, slice.VertexCount, 1, 0, 0);
            }
        }

        // Render each translucent ghost with a frontmost-surface depth prepass followed by an
        // EQUAL color pass so interior limbs never double-blend or punch holes in the torso.
        for (int g = 0; g < groups.Count; g++)
        {
            List<int> meshIndices = groups[g].MeshIndices;
            SDL_BindGPUGraphicsPipeline(pass, prepassPipeline);
            DrawGhostSlices(meshIndices, colorSubpass: false);
            SDL_BindGPUGraphicsPipeline(pass, colorPipeline);
            DrawGhostSlices(meshIndices, colorSubpass: true);
        }
    }

    private unsafe void EncodeLot(
        nint pass,
        nint command,
        Vector2 canvas,
        int sampleCount = SDL_GPU_SAMPLECOUNT_1,
        SDL_Rect? clipScissor = null,
        bool deferTranslucentAvatars = false,
        Vector2? originOverride = null,
        float? scaleOverride = null,
        LotZoom? zoomOverride = null,
        bool skipTerrainAndRoads = false,
        SimsSDL.Core.SceneViewport? viewportOverride = null,
        bool shadowDepthOnly = false,
        bool shadowBackLayer = false,
        ShadowItemFilter shadowFilter = ShadowItemFilter.All,
        bool skipRoofs = false)
    {
        if (Scene is not { } scene || (viewportOverride ?? Viewport(canvas)) is not { } viewport)
        {
            return;
        }

        float scale = scaleOverride ?? viewport.Scale;
        Vector2 origin = originOverride ?? viewport.Origin;

        LotZoom zoom = zoomOverride ?? EffectiveVisualZoom;
        LotZoom assetZoom = zoomOverride ?? AssetZoomForScale(scale, zoom);
        float artTexelScale = scale / assetZoom.Factor();
        bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f
            && (scaleOverride is not null || !IsZoomInterpolating);
        nint artSampler = settledIntegerUi ? GPU.PixelSampler : GPU.Sampler;
        nint spriteSampler = AntiAliasedSprites ? GPU.Sampler : artSampler;
        bool spriteMinified = artTexelScale < 0.99f;
        nint colorSpriteSampler = AntiAliasedSprites && spriteMinified ? GPU.AnisoSampler : spriteSampler;
        SimsSDL.Core.SceneLighting? lighting = ActiveLighting(scene);
        IReadOnlyDictionary<string, float>? blackboard = PluginEffectsActive ? ClientPlugins?.Blackboard : null;
        float Bb(string key, float fallback = 0f) =>
            blackboard is not null && blackboard.TryGetValue(key, out float v) ? v : fallback;
        bool enhancedShadowsActive = PluginEffectsActive && LightingEnabled && ShadowsEnabled && Bb("lighting.shadows") > 0.01f;
        string? terrainOverride = PluginEffectsActive ? ClientPlugins?.ActiveTerrainShaderPath : null;
        bool IsOutsideRoom(int? room) =>
            room is not int r || lighting is null || r < 0 || r >= lighting.Rooms.Count || lighting.Rooms[r].Outside;

        var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
        if (clipScissor is { } clip)
        {
            int left = Math.Max(scissor.x, clip.x);
            int top = Math.Max(scissor.y, clip.y);
            int right = Math.Min(scissor.x + scissor.w, clip.x + clip.w);
            int bottom = Math.Min(scissor.y + scissor.h, clip.y + clip.h);
            scissor = new SDL_Rect { x = left, y = top, w = Math.Max(0, right - left), h = Math.Max(0, bottom - top) };
            if (scissor.w == 0 || scissor.h == 0)
            {
                return;
            }
        }
        float clipLeft = scissor.x;
        float clipTop = scissor.y;
        float clipRight = scissor.x + scissor.w;
        float clipBottom = scissor.y + scissor.h;
        SDL_SetGPUScissor(pass, in scissor);

        (GPUContext.Program Program, GPUContext.DepthMode Depth)? currentPipeline = null;
        (nint Tex, nint Sampler)? currentSingleSampler = null;
        (nint T0, nint S0, nint T1, nint S1)? currentDualSamplers = null;
        nint currentVertexBuffer = 0;
        bool atlasBatching = !AntiAliasedSprites || !spriteMinified;
        int atlasCount = 0;
        int atlasPage = 0;
        bool atlasFringe = false;
        GPUContext.DepthMode atlasMode = GPUContext.DepthMode.Mesh;
        GPUContext.DepthMode atlasEdgeMode = GPUContext.DepthMode.MeshEdge;

        void Bind(GPUContext.Program program, GPUContext.DepthMode depth)
        {
            if (atlasCount > 0)
            {
                FlushAtlas();
            }

            if (currentPipeline is { } current && current.Program == program && current.Depth == depth)
            {
                return;
            }

            string? fragOverride = program == GPUContext.Program.Terrain ? terrainOverride : null;
            nint resolved = sampleCount == SDL_GPU_SAMPLECOUNT_1 && fragOverride is null
                ? (program, depth) switch
                {
                    (GPUContext.Program.SpriteDepth, GPUContext.DepthMode.Mesh) => GPU.SpriteDepthPipeline,
                    (GPUContext.Program.SpriteDepth, GPUContext.DepthMode.MeshEdge) => GPU.SpriteDepthEdgePipeline,
                    _ => GPU.Pipeline(program, depth, sampleCount),
                }
                : GPU.Pipeline(program, depth, sampleCount, fragOverride);
            SDL_BindGPUGraphicsPipeline(pass, resolved);
            currentPipeline = (program, depth);
            currentSingleSampler = null;
            currentDualSamplers = null;
        }

        bool BindTexture(GPUTexture texture, nint sampler)
        {
            if (atlasCount > 0)
            {
                FlushAtlas();
            }

            nint th = texture.Handle;
            if (th == nint.Zero)
            {
                return false;
            }

            if (currentSingleSampler is { } cur && cur.Tex == th && cur.Sampler == sampler)
            {
                return true;
            }

            var binding = new SDL_GPUTextureSamplerBinding { texture = th, sampler = sampler };
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
            currentSingleSampler = (th, sampler);
            currentDualSamplers = null;
            return true;
        }

        bool BindTextures(GPUTexture first, nint firstSampler, GPUTexture second, nint secondSampler)
        {
            if (atlasCount > 0)
            {
                FlushAtlas();
            }

            nint t0 = first.Handle;
            nint t1 = second.Handle;
            if (t0 == nint.Zero || t1 == nint.Zero)
            {
                return false;
            }

            if (currentDualSamplers is { } cur && cur.T0 == t0 && cur.S0 == firstSampler && cur.T1 == t1 && cur.S1 == secondSampler)
            {
                return true;
            }

            SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
            bindings[0] = new SDL_GPUTextureSamplerBinding { texture = t0, sampler = firstSampler };
            bindings[1] = new SDL_GPUTextureSamplerBinding { texture = t1, sampler = secondSampler };
            SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
            currentDualSamplers = (t0, firstSampler, t1, secondSampler);
            currentSingleSampler = null;
            return true;
        }

        bool BindVertices(GPUBuffer buffer)
        {
            if (atlasCount > 0)
            {
                FlushAtlas();
            }

            nint handle = buffer.Handle;
            if (handle == nint.Zero)
            {
                return false;
            }

            if (currentVertexBuffer == handle)
            {
                return true;
            }

            currentVertexBuffer = handle;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
            return true;
        }

        void Push(in Quad quad)
        {
            if (atlasCount > 0)
            {
                FlushAtlas();
            }

            Quad copy = quad;
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&copy), (uint)sizeof(Quad));
        }

        void Draw(uint vertexCount)
        {
            if (atlasCount > 0)
            {
                FlushAtlas();
            }

            SDL_DrawGPUPrimitives(pass, vertexCount, 1, 0, 0);
        }

        void DrawAtlasBatch(Vector4[] batch, int count, GPUContext.DepthMode mode, SpriteAtlasPage page)
        {
            Bind(GPUContext.Program.SpriteDepthAtlas, mode);
            if (!BindTextures(page.Color, colorSpriteSampler, page.Depth, GPU.PixelSampler))
            {
                return;
            }

            batch[0] = new Vector4(canvas.X, canvas.Y, 0f, 0f);
            fixed (Vector4* data = batch)
            {
                SDL_PushGPUVertexUniformData(command, 0, (nint)data, (uint)(sizeof(Vector4) * (SpriteAtlasBatchHeader + count * SpriteAtlasInstanceVectors)));
            }

            Draw((uint)(6 * count));
        }

        void FlushAtlas()
        {
            int count = atlasCount;
            atlasCount = 0;
            SpriteAtlasPage page = _spriteAtlasPages[atlasPage];
            DrawAtlasBatch(_spriteAtlasBatch, count, atlasMode, page);
            if (atlasFringe)
            {
                DrawAtlasBatch(_spriteAtlasEdgeBatch, count, atlasEdgeMode, page);
            }
        }

        bool QueueAtlasSprite(GPUTexture colorTex, GPUTexture depthTex, Vector4 screenRect, bool flip, Vector4 tint, Vector4 interval, GPUContext.DepthMode mode, bool fringe)
        {
            if (!atlasBatching || !TryGetSpriteAtlasSlot(command, colorTex, depthTex, out SpriteAtlasSlot slot))
            {
                return false;
            }

            float lean = tint.W < 0f ? (tint.W + 1f) * screenRect.W : 0f;
            var bounds = new Vector4(screenRect.X - 1f + MathF.Min(0f, lean), screenRect.Y - 1f,
                screenRect.X + screenRect.Z + 1f + MathF.Max(0f, lean), screenRect.Y + screenRect.W + 1f);
            if (atlasCount > 0)
            {
                bool compatible = atlasPage == slot.Page && atlasFringe == fringe && atlasMode == mode && atlasCount < SpriteAtlasBatchCapacity;
                if (compatible && fringe)
                {
                    for (int i = 0; i < atlasCount; i++)
                    {
                        Vector4 other = _spriteAtlasBatchRects[i];
                        if (bounds.X < other.Z && other.X < bounds.Z && bounds.Y < other.W && other.Y < bounds.W)
                        {
                            compatible = false;
                            break;
                        }
                    }
                }

                if (!compatible)
                {
                    FlushAtlas();
                }
            }

            if (atlasCount == 0)
            {
                atlasPage = slot.Page;
                atlasFringe = fringe;
                atlasMode = mode;
            }

            int at = SpriteAtlasBatchHeader + atlasCount * SpriteAtlasInstanceVectors;
            var atlasRect = new Vector4(slot.X, slot.Y, flip ? -colorTex.Width : colorTex.Width, colorTex.Height);
            _spriteAtlasBatch[at] = screenRect;
            _spriteAtlasBatch[at + 1] = atlasRect;
            _spriteAtlasBatch[at + 2] = interval;
            _spriteAtlasBatch[at + 3] = tint;
            if (fringe)
            {
                _spriteAtlasEdgeBatch[at] = screenRect;
                _spriteAtlasEdgeBatch[at + 1] = atlasRect;
                _spriteAtlasEdgeBatch[at + 2] = interval with { Z = 1.985f };
                _spriteAtlasEdgeBatch[at + 3] = tint;
                _spriteAtlasBatchRects[atlasCount] = bounds;
            }

            atlasCount++;
            return true;
        }

        bool bladeDepth = !skipTerrainAndRoads && !scene.ViewingBasement && TerrainDetail > 0 && zoom >= LotZoom.Near;
        void DrawGround()
        {
        if (!shadowDepthOnly && !skipTerrainAndRoads)
        {
            Vector4 outsideTint = EffectiveOutsideTint(lighting);
            ReadOnlySpan<GPUBuffer?> terrainBuffers = [_surroundingsTerrain, _terrainBuffer];
            for (int t = 0; t < terrainBuffers.Length; t++)
            {
                if (terrainBuffers[t] is not { } tBuf)
                {
                    continue;
                }

                float soilDrop = scene.ViewingBasement ? PlacementPreview.StoryLiftPerLevel * scale : 0f;
                var transform = new Quad(new Vector4(origin.X, origin.Y + soilDrop, scale, scale), canvas)
                {
                    Tint = scene.ViewingBasement && t == 0 ? outsideTint * new Vector4(0.5f, 0.3f, 0.45f, 1f) : outsideTint,
                    UvRect = new Vector4(TerrainDetail, (float)zoom, 0f, 0f),
                };
                Bind(GPUContext.Program.Terrain, bladeDepth && tBuf == _terrainBuffer ? GPUContext.DepthMode.Mesh : GPUContext.DepthMode.Flat);
                if (BindVertices(tBuf))
                {
                    Push(in transform);
                    Draw((uint)tBuf.Count);
                }
            }

            if (_surroundingsRoads.Count > 0 && !scene.ViewingBasement)
            {
                nint roadSampler = settledIntegerUi ? artSampler : GPU.AnisoSampler;
                Bind(GPUContext.Program.Surface, GPUContext.DepthMode.Flat);
                for (int r = 0; r < _surroundingsRoads.Count; r++)
                {
                    (LotScene.Mesh roadMesh, MeshSlice roadSlice) = _surroundingsRoads[r];
                    int roadTexIdx = roadMesh.TextureFor(assetZoom);
                    if ((uint)roadTexIdx >= (uint)_sceneTextures.Count)
                    {
                        continue;
                    }

                    GPUTexture roadTex = _sceneTextures[roadTexIdx];
                    if (roadTex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
                    {
                        continue;
                    }

                    var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
                    {
                        Tint = outsideTint,
                        DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(roadSlice.FirstVertex), 0f, 0f, 0f),
                    };
                    if (BindTexture(roadTex, roadSampler) && BindVertices(roadSlice.Buffer))
                    {
                        Push(in transform);
                        Draw(roadSlice.VertexCount);
                    }
                }
            }
        }

        if (!shadowDepthOnly && ShowsPlacement && BuildGridEnabled && _buildGridLevel1Buffer is not null && !scene.ViewingBasement)
        {
            var gridQuad = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas);
            Bind(GPUContext.Program.Placement, GPUContext.DepthMode.Flat);
            if (BindVertices(_buildGridLevel1Buffer))
            {
                Push(in gridQuad);
                Draw((uint)_buildGridLevel1Buffer.Count);
            }
        }

        }

        void DrawFloorShadow(LotScene.Sprite sprite, bool forceShadow = false, float opacity = 1f)
        {
            if (shadowDepthOnly || !ShadowsEnabled || !LiveMode || scale < 0.22f || sprite.Wall is not null ||
                (enhancedShadowsActive && !forceShadow) ||
                sprite.FloorShadowImage(zoom) is not { } shadow)
            {
                return;
            }

            var shadowRect = new Vector4(sprite.X + shadow.X, sprite.Y + shadow.Y, shadow.Width, shadow.Height);
            if (origin.X + (shadowRect.X + shadowRect.Z) * scale < clipLeft ||
                origin.Y + (shadowRect.Y + shadowRect.W) * scale < clipTop ||
                origin.X + shadowRect.X * scale >= clipRight ||
                origin.Y + shadowRect.Y * scale >= clipBottom)
            {
                return;
            }

            if ((uint)shadow.Texture >= (uint)_sceneTextures.Count)
            {
                return;
            }
            var screenRect = new Vector4(origin.X + shadowRect.X * scale, origin.Y + shadowRect.Y * scale, shadowRect.Z * scale, shadowRect.W * scale);
            GPUTexture shadowTex = _sceneTextures[shadow.Texture];
            Bind(GPUContext.Program.Sprite, GPUContext.DepthMode.Flat);
            if (!BindTexture(shadowTex, colorSpriteSampler))
            {
                return;
            }
            var shadowQuad = new Quad(
                screenRect,
                canvas,
                opacity: opacity)
            {
                DepthInterval = new Vector4(0f, 0f, 0f, 1f),
                Tint = new Vector4(opacity),
            };
            Push(in shadowQuad);
            Draw(6);
        }

        bool trackPlants = !shadowDepthOnly && scaleOverride is null;
        if (trackPlants) _currPluginDynSprites.Clear();

        void DrawSprite(LotScene.Sprite sourceSprite, SpritePassMode passMode)
        {
            if (!skipRoofs && scene.RoofsVisible == true && sourceSprite.Junction is { Down: false, Roofed: true })
            {
                return;
            }

            if (IsPostAmbientOverlaySprite(sourceSprite) || (zoom == LotZoom.Far && sourceSprite.HideAtFarZoom == true))
            {
                return;
            }

            if (shadowDepthOnly &&
                (passMode == SpritePassMode.EdgeFringe ||
                 sourceSprite.HideAtFarZoom == true ||
                 (sourceSprite.DepthTexture is null &&
                  !(ShowsPlacement && sourceSprite.Wall is not null && WallPaintPreview is not null))))
            {
                return;
            }

            if (passMode == SpritePassMode.EdgeFringe &&
                sourceSprite.DepthTexture is null &&
                !(ShowsPlacement && sourceSprite.Wall is not null && WallPaintPreview is not null))
            {
                return;
            }

            bool useWallPaint = false;
            Vector2 offset = Vector2.Zero;
            LotScene.Sprite sprite = sourceSprite;
            if (ShowsPlacement &&
                sourceSprite.Wall is { } wall &&
                WallPaintPreview is { } preview &&
                _wallPaintTextures.Count == preview.Scene.Textures.Count &&
                _wallPaintByWall.TryGetValue(wall, out LotScene.Sprite? candidate))
            {
                sprite = candidate;
                useWallPaint = true;
                offset = new Vector2(preview.X, preview.Y);
            }

            int texture = sprite.Texture;
            int? depthTexture = sprite.DepthTexture;
            var rect = new Vector4(sprite.X + offset.X, sprite.Y + offset.Y, sprite.Width, sprite.Height);
            if (sprite.Image(assetZoom) is { } image)
            {
                texture = image.Texture;
                depthTexture = image.DepthTexture;
                rect = new Vector4(sprite.X + offset.X + image.X, sprite.Y + offset.Y + image.Y, image.Width, image.Height);
            }

            if ((passMode == SpritePassMode.EdgeFringe || shadowDepthOnly) && depthTexture is null)
            {
                return;
            }

            var screenRect = SpritePlacement(sprite, rect, origin, scale, trackPlants, out var bounds, out float slope);
            if (origin.X + bounds.Z * scale < clipLeft ||
                origin.Y + (rect.Y + rect.W) * scale < clipTop ||
                origin.X + bounds.X * scale >= clipRight ||
                origin.Y + rect.Y * scale >= clipBottom)
            {
                return;
            }

            if (scale < 0.22f &&
                sprite.Wall is null &&
                sprite.ArchitectureDepth is null &&
                sprite.Junction is null &&
                MathF.Max(rect.Z, rect.W) * scale < (scale < 0.14f ? 3.5f : 2.2f))
            {
                return;
            }

            IReadOnlyList<GPUTexture> colorList = useWallPaint ? _wallPaintTextures : _sceneTextures;
            if ((uint)texture >= (uint)colorList.Count)
            {
                return;
            }
            bool finishPreview = !useWallPaint && sprite.ObjectID is { } target && _finishParts.Contains(target)
                && _finishTextures.ContainsKey(texture);
            GPUTexture colorTex = finishPreview ? _finishTextures[texture] : colorList[texture];
            if (colorTex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
            {
                return;
            }
            Vector4 spriteTint = SpriteTint(EffectiveRoomTint(lighting, sprite.Room), slope);
            if (trackPlants && sprite.Foliage is not null && _breezeStrength > 0f && passMode != SpritePassMode.EdgeFringe)
                _currPluginDynSprites.Add(new RenderedDynSprite(sprite.ObjectID ?? 0, colorTex.Handle, 0,
                    bounds.X, bounds.Y, bounds.Z - bounds.X, bounds.W - bounds.Y, sprite.Flip,
                    sprite.Level ?? 1, sprite.Layer ?? 0, sprite.Depth ?? 0f, slope));

            if (depthTexture is int dt)
            {
                if ((uint)dt >= (uint)colorList.Count)
                {
                    return;
                }
                GPUContext.DepthMode depthMode = shadowDepthOnly
                    ? (shadowBackLayer ? GPUContext.DepthMode.MeshDepthBack : GPUContext.DepthMode.MeshDepthPrepass)
                    : (passMode == SpritePassMode.EdgeFringe ? GPUContext.DepthMode.MeshEdge : GPUContext.DepthMode.Mesh);
                GPUTexture depthTex = colorList[dt];
                float depthNear = sprite.DepthNear ?? 0f;
                float depthFar = sprite.DepthFar ?? 0f;
                if (shadowDepthOnly && shadowBackLayer)
                {
                    const float spriteBackShellDepth = 0.00135f;
                    depthNear = MathF.Min(0.999f, depthNear + spriteBackShellDepth);
                    depthFar = MathF.Min(0.999f, depthFar + spriteBackShellDepth);
                }
                float coreAlphaCutoff = shadowDepthOnly ? 0.15f : (scale < 0.14f ? 0.45f : 0.985f);
                bool pointSample = !useWallPaint && scene.Textures[texture].PointSample;
                if (pointSample) screenRect += PointSampleOffset;
                Vector4 depthInterval = passMode switch
                {
                    SpritePassMode.Single => new Vector4(depthNear, depthFar, coreAlphaCutoff, 0f),
                    SpritePassMode.OpaqueCore => new Vector4(depthNear, depthFar, coreAlphaCutoff,
                        pointSample ? 0f : shadowDepthOnly ? MathF.Max(1f, SpriteCoreModeFlag) : SpriteCoreModeFlag),
                    SpritePassMode.EdgeFringe => new Vector4(depthNear, depthFar, -0.985f, pointSample ? -1f : SpriteFringeModeFlag),
                    _ => default,
                };
                if (passMode == SpritePassMode.EdgeFringe)
                {
                    if (!finishPreview && depthMode == GPUContext.DepthMode.MeshEdge &&
                        QueueAtlasSprite(colorTex, depthTex, screenRect, sprite.Flip, spriteTint, depthInterval, GPUContext.DepthMode.Mesh, fringe: true))
                    {
                        return;
                    }

                    DrawDepthSprite(GPUContext.DepthMode.Mesh, depthInterval);
                    DrawDepthSprite(depthMode, depthInterval with { Z = 1.985f });
                }
                else if (finishPreview || !QueueAtlasSprite(colorTex, depthTex, screenRect, sprite.Flip, spriteTint, depthInterval, depthMode, fringe: false))
                {
                    DrawDepthSprite(depthMode, depthInterval);
                }

                void DrawDepthSprite(GPUContext.DepthMode mode, Vector4 interval)
                {
                    Bind(GPUContext.Program.SpriteDepth, mode);
                    if (!BindTextures(colorTex, colorSpriteSampler, depthTex, GPU.PixelSampler))
                    {
                        return;
                    }
                    var quad = new Quad(screenRect, canvas, sprite.Flip)
                    {
                        DepthInterval = interval,
                        Tint = spriteTint,
                    };
                    Push(in quad);
                    Draw(6);
                }
            }
            else
            {
                Bind(GPUContext.Program.Sprite, GPUContext.DepthMode.Flat);
                if (!BindTexture(colorTex, colorSpriteSampler))
                {
                    return;
                }
                var quad = new Quad(screenRect, canvas, sprite.Flip)
                {
                    DepthInterval = new Vector4(0f, 0f, 8.0f / 31.0f, SpriteCoreModeFlag),
                    Tint = spriteTint,
                };
                Push(in quad);
                Draw(6);
            }
        }

        SpritePassMode primaryPass = SpritePassMode.OpaqueCore;
        bool drewSurroundingsShadows = shadowDepthOnly || skipTerrainAndRoads || _surroundingsDecorations.Count == 0 || scene.ViewingBasement;
        bool drewSurroundingsSprites = drewSurroundingsShadows;
        float surroundingsShadowOpacity = enhancedShadowsActive
            ? 0.50f * (1f - Math.Clamp(Bb("lighting.nightGlow"), 0f, 1f) * 0.80f)
            : Math.Clamp(((lighting?.Outside.Multiplier.X ?? 1f) - 0.35f) / 0.65f, 0.20f, 1f);
        int lastShadowLevel = 0;
        bool drewFloorBrush = false;
        bool drewLevel2BuildGrid = false;

        void DrawLevel2BuildGridIfNeeded()
        {
            if (shadowDepthOnly || !ShowsPlacement || !BuildGridEnabled || drewLevel2BuildGrid || scene.SelectedLevel < 2 || _buildGridLevel2Buffer is null)
            {
                return;
            }

            drewLevel2BuildGrid = true;
            var gridQuad = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas);
            Bind(GPUContext.Program.Placement, GPUContext.DepthMode.Flat);
            if (BindVertices(_buildGridLevel2Buffer))
            {
                Push(in gridQuad);
                Draw((uint)_buildGridLevel2Buffer.Count);
            }
        }

        bool drewFoundationBuildGrid = false;

        void DrawFoundationBuildGridIfNeeded()
        {
            if (shadowDepthOnly || !ShowsPlacement || !BuildGridEnabled || drewFoundationBuildGrid || _buildGridFoundationBuffer is null)
            {
                return;
            }

            drewFoundationBuildGrid = true;
            var gridQuad = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas);
            Bind(GPUContext.Program.Placement, GPUContext.DepthMode.Flat);
            if (BindVertices(_buildGridFoundationBuffer))
            {
                Push(in gridQuad);
                Draw((uint)_buildGridFoundationBuffer.Count);
            }
        }

        void DrawFloorBrushIfNeeded()
        {
            if (shadowDepthOnly || !ShowsPlacement || drewFloorBrush || _floorBrushBuffer is null || _floorBrushTexture is null)
            {
                return;
            }

            drewFloorBrush = true;
            var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
            {
                Tint = Vector4.One,
            };
            Bind(GPUContext.Program.Surface, GPUContext.DepthMode.Flat);
            if (!BindTexture(_floorBrushTexture, artSampler) || !BindVertices(_floorBrushBuffer))
            {
                return;
            }
            Push(in transform);
            Draw((uint)_floorBrushBuffer.Count);
        }

        (int Level, int Layer) ItemGroup(SceneDrawItem item) => item.Kind switch
        {
            SceneDrawItem.ItemKind.Sprite => (uint)item.Index < (uint)scene.Sprites.Count
                ? (scene.Sprites[item.Index].Level ?? 1, scene.Sprites[item.Index].Layer ?? 0)
                : (1, 0),
            _ => scene.Meshes is { } itemMeshes && (uint)item.Index < (uint)itemMeshes.Count
                ? (itemMeshes[item.Index].Level ?? 1, itemMeshes[item.Index].Layer ?? 1)
                : (1, 1),
        };

        for (int phase = 0; phase < 2; phase++)
        {
        bool buriedPhase = phase == 0;
        List<SceneDrawItem> items = buriedPhase ? _buriedItems : _drawItems;
        if (buriedPhase && shadowDepthOnly)
        {
            continue;
        }

        if (!buriedPhase)
        {
            if (_buriedItems.Count > 0 && !shadowDepthOnly && DepthResetQuad() is var (resetBuffer, resetTexture))
            {
                Bind(GPUContext.Program.Surface, GPUContext.DepthMode.DepthReset);
                if (BindTexture(resetTexture, GPU.PixelSampler) && BindVertices(resetBuffer))
                {
                    var reset = new Quad(new Vector4(0f, 0f, canvas.X, canvas.Y), canvas);
                    Push(in reset);
                    Draw((uint)resetBuffer.Count);
                }
            }

            DrawGround();
        }

        int sliceStart = 0;
        while (sliceStart < items.Count)
        {
            (int itemLevel, int itemLayer) = ItemGroup(items[sliceStart]);
            int sliceEnd = sliceStart + 1;
            while (sliceEnd < items.Count)
            {
                (int nextLevel, int nextLayer) = ItemGroup(items[sliceEnd]);
                if (nextLevel != itemLevel || nextLayer != itemLayer)
                {
                    break;
                }

                sliceEnd += 1;
            }

            int itemElevation = LotScene.Elevation(itemLevel);
            int viewElevation = LotScene.Elevation(scene.SelectedLevel);
            if (!buriedPhase && (itemElevation >= viewElevation || (itemElevation == viewElevation - 1 && itemLayer >= 2)))
            {
                DrawLevel2BuildGridIfNeeded();
            }

            if (!buriedPhase && (itemLevel > 1 || itemLayer >= 1))
            {
                DrawFoundationBuildGridIfNeeded();
            }

            if (!buriedPhase && (itemElevation > viewElevation || (itemElevation == viewElevation && itemLayer >= 1)))
            {
                DrawFloorBrushIfNeeded();
            }

            if (!shadowDepthOnly && !buriedPhase && itemLayer >= 1 && lastShadowLevel < itemLevel)
            {
                lastShadowLevel = itemLevel;
                if (!drewSurroundingsShadows && itemLevel >= 1)
                {
                    drewSurroundingsShadows = true;
                    for (int s = 0; s < _surroundingsDecorations.Count; s++)
                    {
                        DrawFloorShadow(_surroundingsDecorations[s], forceShadow: !enhancedShadowsActive, opacity: surroundingsShadowOpacity);
                    }
                }
                for (int s = 0; s < _activeShadowSpriteIndices.Count; s++)
                {
                    int shadowSpriteIdx = _activeShadowSpriteIndices[s];
                    if ((uint)shadowSpriteIdx >= (uint)scene.Sprites.Count)
                    {
                        continue;
                    }
                    LotScene.Sprite sprite = scene.Sprites[shadowSpriteIdx];
                    if ((sprite.Level ?? 1) == itemLevel)
                    {
                        DrawFloorShadow(sprite);
                    }
                }

                if (!enhancedShadowsActive && scene.Meshes is not null)
                {
                    foreach (LotScene.Mesh mesh in scene.Meshes)
                    {
                        if ((mesh.Level ?? 1) != itemLevel ||
                            !ShadowsEnabled || !LiveMode || scale < 0.22f ||
                            mesh.FloorShadowImage(zoom) is not { } shadow ||
                            (uint)shadow.Texture >= (uint)_sceneTextures.Count)
                        {
                            continue;
                        }

                        var shadowRect = new Vector4(shadow.X, shadow.Y, shadow.Width, shadow.Height);
                        if (origin.X + (shadowRect.X + shadowRect.Z) * scale < clipLeft ||
                            origin.Y + (shadowRect.Y + shadowRect.W) * scale < clipTop ||
                            origin.X + shadowRect.X * scale >= clipRight ||
                            origin.Y + shadowRect.Y * scale >= clipBottom)
                        {
                            continue;
                        }

                        var screenShadowRect = new Vector4(origin.X + shadowRect.X * scale, origin.Y + shadowRect.Y * scale, shadowRect.Z * scale, shadowRect.W * scale);
                        GPUTexture meshShadowTex = _sceneTextures[shadow.Texture];
                        Bind(GPUContext.Program.Sprite, GPUContext.DepthMode.Flat);
                        if (!BindTexture(meshShadowTex, colorSpriteSampler))
                        {
                            continue;
                        }
                        var shadowQuad = new Quad(
                            screenShadowRect,
                            canvas)
                        {
                            DepthInterval = new Vector4(0f, 0f, 0f, 1f),
                            Tint = Vector4.One,
                        };
                        Push(in shadowQuad);
                        Draw(6);
                    }
                }
            }

            PendingMeshBatch? pendingMesh = null;
            void FlushPendingMesh()
            {
                if (pendingMesh is not { } batch)
                {
                    return;
                }

                pendingMesh = null;
                var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
                {
                    Tint = batch.Tint,
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(batch.FirstVertex), 0f, 0f, 0f),
                    UvRect = new Vector4(batch.UVRectX, batch.SunDir.X, batch.SunDir.Y, batch.SunDir.Z),
                };
                Bind(batch.Program, batch.Depth);
                if (!BindTexture(batch.Texture, batch.Sampler) || !BindVertices(batch.Buffer))
                {
                    return;
                }
                Push(in transform);
                Draw(batch.VertexCount);
            }

            float nightGlow = Bb("lighting.nightGlow");
            Vector3 currentSun = SunOverride ?? new Vector3(Bb("lighting.sunUp", 1f), Bb("lighting.sunToward"), Bb("lighting.sunRight"));
            Vector3 roofSunDir = ResolveRoofSunDirection(SuppressVanillaLightingActive, currentSun, nightGlow);

            float ItemSortDepth(SceneDrawItem item) => item.Kind switch
            {
                SceneDrawItem.ItemKind.Sprite => (uint)item.Index < (uint)scene.Sprites.Count
                    ? (scene.Sprites[item.Index].Depth ?? item.Index)
                    : 0f,
                _ => scene.Meshes is { } itemMeshes && (uint)item.Index < (uint)itemMeshes.Count
                    ? itemMeshes[item.Index].Depth
                    : 0f,
            };

            bool interleaveSurroundingsHere = !drewSurroundingsSprites && itemLevel == 1 && itemLayer == 1;
            if (!drewSurroundingsSprites && !buriedPhase && (itemLevel > 1 || (itemLevel == 1 && itemLayer > 1)))
            {
                drewSurroundingsSprites = true;
                bool anyDepth = false;
                for (int d = 0; d < _surroundingsDecorations.Count; d++)
                {
                    if (_surroundingsDecorations[d].DepthTexture is not null) anyDepth = true;
                    DrawSprite(_surroundingsDecorations[d], primaryPass);
                }
                if (anyDepth && scale >= 0.14f)
                {
                    for (int d = 0; d < _surroundingsDecorations.Count; d++)
                        DrawSprite(_surroundingsDecorations[d], SpritePassMode.EdgeFringe);
                }
            }

            int surCursor = 0;
            bool hasDepthSprites = false;
            for (int i = sliceStart; i < sliceEnd; i++)
            {
                SceneDrawItem item = items[i];
                if (interleaveSurroundingsHere)
                {
                    float curDepth = ItemSortDepth(item);
                    while (surCursor < _surroundingsDecorations.Count && (_surroundingsDecorations[surCursor].Depth ?? 0f) <= curDepth)
                    {
                        if (pendingMesh is not null)
                            FlushPendingMesh();
                        LotScene.Sprite surSprite = _surroundingsDecorations[surCursor++];
                        if (surSprite.DepthTexture is not null)
                            hasDepthSprites = true;
                        DrawSprite(surSprite, primaryPass);
                    }
                }
                if (shadowFilter != ShadowItemFilter.All)
                {
                    bool isDynamicCaster = (!item.IsSprite
                            && scene.Meshes is not null
                            && (uint)item.Index < (uint)scene.Meshes.Count
                            && scene.Meshes[item.Index].Floor is null
                            && scene.Meshes[item.Index].Roof is null
                            && scene.Meshes[item.Index].Indicator != true)
                        || (item.IsSprite
                            && (uint)item.Index < (uint)scene.Sprites.Count
                            && scene.Sprites[item.Index].DynamicShadow == true);
                    bool isStatic = !isDynamicCaster;
                    if ((shadowFilter == ShadowItemFilter.StaticOnly) != isStatic)
                    {
                        continue;
                    }
                }
                if (item.IsSprite)
                {
                    if (pendingMesh is not null)
                    {
                        FlushPendingMesh();
                    }

                    if ((uint)item.Index >= (uint)scene.Sprites.Count)
                    {
                        continue;
                    }
                    LotScene.Sprite sprite = scene.Sprites[item.Index];
                    if (sprite.DepthTexture is not null)
                    {
                        hasDepthSprites = true;
                    }

                    DrawSprite(sprite, primaryPass);
                }
                else
                {
                    int index = item.Index;
                    if (index < _meshBounds.Length)
                    {
                        Vector4 b = _meshBounds[index];
                        if (origin.X + b.Z * scale < clipLeft ||
                            origin.Y + b.W * scale < clipTop ||
                            origin.X + b.X * scale >= clipRight ||
                            origin.Y + b.Y * scale >= clipBottom)
                        {
                            continue;
                        }
                    }

                    if (scene.Meshes is null || index >= scene.Meshes.Count || index >= _meshSlices.Count || _meshSlices[index] is not { } slice)
                    {
                        continue;
                    }

                    LotScene.Mesh mesh = scene.Meshes[index];
                    if (skipRoofs && mesh.Roof is not null)
                    {
                        continue;
                    }
                    if (ShowsPlacement && _poolErasePreview is { } erase && mesh.Floor is { } surface &&
                        (surface.Pattern == 65535 || surface.PoolDeck) && erase.Contains((surface.X, surface.Y)))
                    {
                        continue;
                    }
                    if (skipTerrainAndRoads && mesh.Floor is { } floor && (mesh.Level ?? 1) == 1 && floor.Pattern is 9 or 10 or 11 or 65534)
                    {
                        continue;
                    }
                    if (IsTranslucentAvatarMesh(mesh) || (deferTranslucentAvatars && mesh.Indicator == true))
                    {
                        continue;
                    }

                    bool unlit = mesh.Unlit == true;
                    GPUContext.Program prog = unlit ? GPUContext.Program.Surface : GPUContext.Program.Avatar;
                    GPUContext.DepthMode depthMode = unlit && mesh.Raised != true && (mesh.Floor is null || (mesh.Floor.Pattern != 65535 && (mesh.Level ?? 1) == 1))
                        && !(LayerGroundFloorDepth && mesh.Floor is not null)
                        ? GPUContext.DepthMode.Flat
                        : mesh.Roof is { Part: "edge" }
                            ? GPUContext.DepthMode.MeshEdge
                            : GPUContext.DepthMode.Mesh;
                    if (shadowDepthOnly)
                    {
                        if (depthMode == GPUContext.DepthMode.Flat || mesh.Roof is not null || mesh.Indicator == true)
                        {
                            continue;
                        }

                        depthMode = shadowBackLayer ? GPUContext.DepthMode.MeshDepthBack : GPUContext.DepthMode.MeshDepthPrepass;
                    }
                    if (bladeDepth && !buriedPhase && IsLawnBorderFloor(mesh))
                        depthMode = GPUContext.DepthMode.MeshEdge;
                    int meshTexIdx = mesh.TextureFor(assetZoom);
                    if ((uint)meshTexIdx >= (uint)_sceneTextures.Count)
                    {
                        continue;
                    }
                    GPUTexture tex = _sceneTextures[meshTexIdx];
                    if (tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
                    {
                        continue;
                    }
                    nint samp = mesh.Roof is { Part: "gable" or "shingle" }
                        ? (settledIntegerUi && assetZoom == LotZoom.Near ? GPU.PixelRepeatSampler : GPU.RoofSampler)
                        : mesh.Roof is { Part: not "edge" }
                            ? GPU.RoofSampler
                            : mesh.Floor is not null
                                ? (settledIntegerUi ? artSampler : GPU.AnisoSampler)
                                : GPU.AnisoSampler;
                    Vector4 tint = EffectiveRoomTint(lighting, mesh.Room);
                    if (mesh.Tint is { Count: 4 } meshTint)
                    {
                        tint *= new Vector4(meshTint[0], meshTint[1], meshTint[2], meshTint[3]);
                    }
                    float uvX = !unlit && mesh.Roof is not null
                        ? (mesh.Roof.Part is "gable" or "shingle" ? 1f : 2f)
                        : !unlit && CharacterDetail == 0 ? 1f
                        : !unlit && mesh.ObjectID > 0 && mesh.Tint is null && !IsOutsideRoom(mesh.Room) ? -1f : 0f;
                    Vector3 sunDir = !unlit
                        ? (mesh.Roof is not null
                            ? roofSunDir
                            : (SuppressVanillaLightingActive ? (IsOutsideRoom(mesh.Room) ? roofSunDir : Vector3.UnitY) : Vector3.Zero))
                        : Vector3.Zero;

                    if (pendingMesh is { } existing &&
                        existing.Program == prog &&
                        existing.Depth == depthMode &&
                        existing.Texture.Handle == tex.Handle &&
                        existing.Sampler == samp &&
                        existing.Buffer.Handle == slice.Buffer.Handle &&
                        existing.Tint == tint &&
                        existing.UVRectX == uvX &&
                        existing.SunDir == sunDir &&
                        existing.FirstVertex + existing.VertexCount == slice.FirstVertex)
                    {
                        existing.VertexCount += slice.VertexCount;
                        pendingMesh = existing;
                    }
                    else
                    {
                        if (pendingMesh is not null)
                        {
                            FlushPendingMesh();
                        }

                        pendingMesh = new PendingMeshBatch
                        {
                            Program = prog,
                            Depth = depthMode,
                            Texture = tex,
                            Sampler = samp,
                            Buffer = slice.Buffer,
                            Tint = tint,
                            UVRectX = uvX,
                            SunDir = sunDir,
                            FirstVertex = slice.FirstVertex,
                            VertexCount = slice.VertexCount,
                        };
                    }
                }
            }

            if (pendingMesh is not null)
            {
                FlushPendingMesh();
            }

            if (interleaveSurroundingsHere)
            {
                while (surCursor < _surroundingsDecorations.Count)
                {
                    LotScene.Sprite surSprite = _surroundingsDecorations[surCursor++];
                    if (surSprite.DepthTexture is not null)
                        hasDepthSprites = true;
                    DrawSprite(surSprite, primaryPass);
                }
                drewSurroundingsSprites = true;
            }

            if (!shadowDepthOnly && hasDepthSprites && scale >= 0.14f)
            {
                int edgeSurCursor = 0;
                for (int i = sliceStart; i < sliceEnd; i++)
                {
                    SceneDrawItem item = items[i];
                    if (interleaveSurroundingsHere)
                    {
                        float curDepth = ItemSortDepth(item);
                        while (edgeSurCursor < _surroundingsDecorations.Count && (_surroundingsDecorations[edgeSurCursor].Depth ?? 0f) <= curDepth)
                        {
                            DrawSprite(_surroundingsDecorations[edgeSurCursor++], SpritePassMode.EdgeFringe);
                        }
                    }
                    if (item.IsSprite && (uint)item.Index < (uint)scene.Sprites.Count)
                    {
                        DrawSprite(scene.Sprites[item.Index], SpritePassMode.EdgeFringe);
                    }
                }
                if (interleaveSurroundingsHere)
                {
                    while (edgeSurCursor < _surroundingsDecorations.Count)
                    {
                        DrawSprite(_surroundingsDecorations[edgeSurCursor++], SpritePassMode.EdgeFringe);
                    }
                }
            }

            sliceStart = sliceEnd;
        }
        }

        if (!drewSurroundingsShadows)
        {
            for (int s = 0; s < _surroundingsDecorations.Count; s++)
            {
                DrawFloorShadow(_surroundingsDecorations[s], forceShadow: !enhancedShadowsActive, opacity: surroundingsShadowOpacity);
            }
        }
        if (!drewSurroundingsSprites)
        {
            bool anyDepth = false;
            for (int d = 0; d < _surroundingsDecorations.Count; d++)
            {
                if (_surroundingsDecorations[d].DepthTexture is not null) anyDepth = true;
                DrawSprite(_surroundingsDecorations[d], primaryPass);
            }
            if (anyDepth && scale >= 0.14f)
            {
                for (int d = 0; d < _surroundingsDecorations.Count; d++)
                    DrawSprite(_surroundingsDecorations[d], SpritePassMode.EdgeFringe);
            }
        }

        if (_floorDepth is { } floorDepth && shadowDepthOnly && !shadowBackLayer && shadowFilter != ShadowItemFilter.DynamicOnly &&
            (uint)floorDepth.Texture < (uint)_sceneTextures.Count)
        {
            var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
            {
                Tint = Vector4.One,
                DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(floorDepth.Slice.FirstVertex), 0f, 0f, 0f),
            };
            Bind(GPUContext.Program.Surface, GPUContext.DepthMode.MeshDepthPrepass);
            if (BindTexture(_sceneTextures[floorDepth.Texture], GPU.Sampler) && BindVertices(floorDepth.Slice.Buffer))
            {
                Push(in transform);
                Draw(floorDepth.Slice.VertexCount);
            }
        }

        if (atlasCount > 0)
        {
            FlushAtlas();
        }

        if (shadowDepthOnly)
        {
            return;
        }

        DrawLevel2BuildGridIfNeeded();
        DrawFoundationBuildGridIfNeeded();
        DrawFloorBrushIfNeeded();

        EncodeLotTail(pass, command, scene, viewport, canvas, sampleCount, clipScissor, deferTranslucentAvatars);
    }

    private unsafe void EncodeLotTail(
        nint pass,
        nint command,
        LotScene scene,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas,
        int sampleCount,
        SDL_Rect? clipScissor,
        bool deferTranslucentAvatars)
    {
        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        LotZoom zoom = EffectiveVisualZoom;
        LotZoom assetZoom = AssetZoomForScale(scale, zoom);
        float artTexelScale = scale / assetZoom.Factor();
        bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f
            && !IsZoomInterpolating;
        nint artSampler = settledIntegerUi ? GPU.PixelSampler : GPU.Sampler;

        if (!deferTranslucentAvatars)
        {
            EncodeTranslucentAvatars(pass, command, canvas, sampleCount, clipScissor);
        }

        void BindTail(GPUContext.Program program, GPUContext.DepthMode depth)
        {
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(program, depth, sampleCount));
        }

        bool BindTailVertices(GPUBuffer buffer)
        {
            nint handle = buffer.Handle;
            if (handle == nint.Zero)
                return false;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
            return true;
        }

        bool BindTailTexture(GPUTexture texture, nint sampler)
        {
            nint th = texture.Handle;
            if (th == nint.Zero)
                return false;
            var binding = new SDL_GPUTextureSamplerBinding { texture = th, sampler = sampler };
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
            return true;
        }

        void PushTail(in Quad quad)
        {
            Quad copy = quad;
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&copy), (uint)sizeof(Quad));
        }

        if (ShowsPlacement && _placementBuffer is not null)
        {
            BindTail(GPUContext.Program.Placement, GPUContext.DepthMode.Flat);
            if (BindTailVertices(_placementBuffer))
            {
                PushTail(new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas));
                SDL_DrawGPUPrimitives(pass, (uint)_placementBuffer.Count, 1, 0, 0);
            }
        }

        void DrawGhost(PlacementPreview.GhostData ghost, IReadOnlyList<GPUTexture> textures, float opacity, Vector2? tip = null, bool unplaceable = false)
        {
            nint lastTex = 0;
            Vector2 shift = Vector2.Zero;
            if (tip is { } bristles && ghost.Scene.Sprites.Count > 0)
            {
                LotScene.Sprite brush = ghost.Scene.Sprites[0];
                var held = brush.Image(zoom) is { } shown
                    ? new Vector4(brush.X + shown.X, brush.Y + shown.Y, shown.Width, shown.Height)
                    : new Vector4(brush.X, brush.Y, brush.Width, brush.Height);
                float tipX = ghost.X + held.X + (brush.Flip ? 0.12f : 0.88f) * held.Z;
                float tipY = ghost.Y + held.Y + 0.1f * held.W;
                shift = bristles - new Vector2(origin.X + tipX * scale, origin.Y + tipY * scale);
            }

            foreach (LotScene.Sprite sprite in ghost.Scene.Sprites)
            {
                int texture = sprite.Texture;
                var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
                if (sprite.Image(zoom) is { } image)
                {
                    texture = image.Texture;
                    rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
                }

                if ((uint)texture >= (uint)textures.Count)
                {
                    continue;
                }
                GPUTexture ghostTex = textures[texture];
                if (ghostTex.Handle == nint.Zero)
                {
                    continue;
                }
                if (ghostTex.Handle != lastTex)
                {
                    if (!BindTailTexture(ghostTex, artSampler))
                        continue;
                    lastTex = ghostTex.Handle;
                }
                var quad = new Quad(
                    new Vector4(origin.X + (ghost.X + rect.X) * scale + shift.X, origin.Y + (ghost.Y + rect.Y) * scale + shift.Y, rect.Z * scale, rect.W * scale),
                    canvas,
                    sprite.Flip,
                    opacity)
                {
                    DepthInterval = new Vector4(0f, 0f, 0f, SpriteCoreModeFlag),
                    Tint = unplaceable ? new Vector4(1f, 0f, 0f, 1f) : Vector4.One,
                };
                PushTail(in quad);
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
            }
        }

        if (ShowsGhost && _placementGhost is { } placementGhost && _ghostTextures.Count == placementGhost.Scene.Textures.Count)
        {
            BindTail(GPUContext.Program.Ghost, GPUContext.DepthMode.Flat);
            DrawGhost(placementGhost, _ghostTextures, 0.6f, unplaceable: PlacementIsValid == false);
        }

        if (ShowsPlacement && _upperPlacementBuffer is not null)
        {
            BindTail(GPUContext.Program.Placement, GPUContext.DepthMode.Flat);
            if (BindTailVertices(_upperPlacementBuffer))
            {
                PushTail(new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas));
                SDL_DrawGPUPrimitives(pass, (uint)_upperPlacementBuffer.Count, 1, 0, 0);
            }
        }

        if (ShowsBuildCursor && BuildCursor is { } cursorGhost && _buildCursorTextures.Count == cursorGhost.Scene.Textures.Count)
        {
            BindTail(GPUContext.Program.Ghost, GPUContext.DepthMode.Flat);
            DrawGhost(cursorGhost, _buildCursorTextures, 1f, BuildCursorTip);
        }
    }

    private static bool IsPostAmbientOverlaySprite(LotScene.Sprite sprite) =>
        sprite.HideAtFarZoom == true && sprite.Room is null && sprite.DepthTexture is null;

    private unsafe void EncodePostAmbientOverlaySprites(
        nint pass,
        nint command,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas,
        int sampleCount,
        bool includeIndicators = true)
    {
        if (Scene is not { } scene || _drawItems.Count == 0)
        {
            return;
        }

        Vector2 origin = viewport.Origin;
        float scale = viewport.Scale;
        LotZoom zoom = EffectiveVisualZoom;

        if (includeIndicators && scene.Meshes is { Count: > 0 } meshes)
        {
            nint meshPipeline = 0;
            nint meshTex = 0;
            nint meshBuf = 0;
            for (int i = 0; i < _drawItems.Count; i++)
            {
                SceneDrawItem item = _drawItems[i];
                if (item.IsSprite || (uint)item.Index >= (uint)meshes.Count || (uint)item.Index >= (uint)_meshSlices.Count)
                {
                    continue;
                }

                LotScene.Mesh mesh = meshes[item.Index];
                if (mesh.Indicator != true || IsTranslucentAvatarMesh(mesh) || _meshSlices[item.Index] is not { } slice)
                {
                    continue;
                }

                int meshTexIdx = mesh.TextureFor(zoom);
                if ((uint)meshTexIdx >= (uint)_sceneTextures.Count)
                {
                    continue;
                }

                GPUTexture tex = _sceneTextures[meshTexIdx];
                if (tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM || tex.Handle == nint.Zero || slice.Buffer.Handle == nint.Zero)
                {
                    continue;
                }

                GPUContext.Program prog = mesh.Unlit == true ? GPUContext.Program.Surface : GPUContext.Program.Avatar;
                nint nextPipeline = GPU.Pipeline(prog, GPUContext.DepthMode.Mesh, sampleCount);
                if (nextPipeline == 0)
                {
                    continue;
                }
                if (nextPipeline != meshPipeline)
                {
                    SDL_BindGPUGraphicsPipeline(pass, nextPipeline);
                    meshPipeline = nextPipeline;
                }

                if (tex.Handle != meshTex)
                {
                    var binding = new SDL_GPUTextureSamplerBinding
                    {
                        texture = tex.Handle,
                        sampler = GPU.AnisoSampler,
                    };
                    SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
                    meshTex = tex.Handle;
                }

                nint bufHandle = slice.Buffer.Handle;
                if (bufHandle != meshBuf)
                {
                    SDL_BindGPUVertexStorageBuffers(pass, 0, &bufHandle, 1);
                    meshBuf = bufHandle;
                }

                Vector4 tint = Vector4.One;
                if (mesh.Tint is { Count: 4 } meshTint)
                {
                    tint *= new Vector4(meshTint[0], meshTint[1], meshTint[2], meshTint[3]);
                }

                var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
                {
                    Tint = tint,
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(slice.FirstVertex), 0f, 0f, 0f),
                    UvRect = new Vector4(! (mesh.Unlit == true) && CharacterDetail == 0 ? 1f : 0f, 0f, 0f, 0f),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, slice.VertexCount, 1, 0, 0);
            }
        }

        if (zoom == LotZoom.Far)
        {
            return;
        }

        nint pipeline = 0;
        nint lastTex = 0;
        nint sampler = AntiAliasedSprites ? GPU.Sampler : GPU.PixelSampler;
        for (int i = 0; i < _drawItems.Count; i++)
        {
            SceneDrawItem item = _drawItems[i];
            if (!item.IsSprite || (uint)item.Index >= (uint)scene.Sprites.Count)
            {
                continue;
            }

            LotScene.Sprite sprite = scene.Sprites[item.Index];
            if (!IsPostAmbientOverlaySprite(sprite))
            {
                continue;
            }

            int texture = sprite.Texture;
            var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
            if (sprite.Image(zoom) is { } image)
            {
                texture = image.Texture;
                rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
            }

            if ((uint)texture >= (uint)_sceneTextures.Count)
            {
                continue;
            }

            GPUTexture colorTex = _sceneTextures[texture];
            if (colorTex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
            {
                continue;
            }

            if (origin.X + (rect.X + rect.Z) * scale < 0f ||
                origin.Y + (rect.Y + rect.W) * scale < 0f ||
                origin.X + rect.X * scale >= canvas.X ||
                origin.Y + rect.Y * scale >= canvas.Y)
            {
                continue;
            }

            if (pipeline == 0)
            {
                pipeline = GPU.Pipeline(GPUContext.Program.Sprite, GPUContext.DepthMode.Flat, sampleCount);
                if (pipeline == 0)
                {
                    return;
                }
                SDL_BindGPUGraphicsPipeline(pass, pipeline);
            }

            if (colorTex.Handle != lastTex)
            {
                var binding = new SDL_GPUTextureSamplerBinding
                {
                    texture = colorTex.Handle,
                    sampler = sampler,
                };
                SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
                lastTex = colorTex.Handle;
            }

            var quad = new Quad(
                new Vector4(origin.X + rect.X * scale, origin.Y + rect.Y * scale, rect.Z * scale, rect.W * scale),
                canvas,
                sprite.Flip)
            {
                DepthInterval = new Vector4(0f, 0f, 8.0f / 31.0f, SpriteCoreModeFlag),
                Tint = Vector4.One,
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
        }
    }

    internal unsafe (byte[] Closed, byte[] Open) RenderLotThumbnailPair(
        int width,
        int height,
        Vector2 origin,
        float scale,
        LotZoom zoom,
        ref GPUTexture? colorClosed,
        ref GPUTexture? colorOpen,
        ref GPUTexture? depth)
    {
        if (colorClosed is null || colorClosed.Width != width || colorClosed.Height != height)
        {
            colorClosed?.Dispose();
            colorClosed = GPU.MakeTexture(width, height, GPUContext.ColorFormat, SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }

        if (colorOpen is null || colorOpen.Width != width || colorOpen.Height != height)
        {
            colorOpen?.Dispose();
            colorOpen = GPU.MakeTexture(width, height, GPUContext.ColorFormat, SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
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

        void RenderSingleTarget(GPUTexture target, GPUTexture depthTex, bool skipRoofs)
        {
            var colorInfo = new SDL_GPUColorTargetInfo
            {
                texture = target.Handle,
                clear_color = new SDL_FColor { r = 0f, g = 0f, b = 0f, a = 0f },
                load_op = SDL_GPU_LOADOP_CLEAR,
                store_op = SDL_GPU_STOREOP_STORE,
            };
            var depthInfo = new SDL_GPUDepthStencilTargetInfo
            {
                texture = depthTex.Handle,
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
                    scaleOverride: scale,
                    zoomOverride: zoom,
                    skipRoofs: skipRoofs);
            }
            finally
            {
                SDL_EndGPURenderPass(pass);
            }
        }

        RenderSingleTarget(colorClosed, depth, skipRoofs: false);
        RenderSingleTarget(colorOpen, depth, skipRoofs: true);

        if (!SDL_SubmitGPUCommandBuffer(command))
        {
            throw new SDLError("SDL_SubmitGPUCommandBuffer");
        }

        byte[] closedRgba = GPU.ReadPixels(colorClosed);
        byte[] openRgba = GPU.ReadPixels(colorOpen);
        return (closedRgba, openRgba);
    }
}
