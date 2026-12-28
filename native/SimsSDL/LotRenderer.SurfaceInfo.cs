using System.Numerics;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private const float SurfaceFlat = 0.25f;
    private const float SurfaceVertical = 0.5f;
    private const float SurfaceRoof = 0.75f;

    private GPUTexture? _surfaceInfoTexture;
    private GPUTexture? _drawnDepth;
    private (int House, long Rev, long SpriteSeq, long AnimSeq, int Orient, int Level, bool Roofs, bool Aa, bool Interp, LotZoom Zoom, int W, int H, Vector2 Origin, float Scale, Vector2 Canvas) _surfaceInfoCacheKey;

    private static Vector4 SurfaceInfoTint(Vector3 normal, float kind) =>
        new(normal.X * 0.5f + 0.5f, normal.Y * 0.5f + 0.5f, normal.Z * 0.5f + 0.5f, kind);

    private static Vector4? WallSurfaceTint(LotScene.Sprite sprite, bool diagonalOpening)
    {
        const float diagonal = 0.70710678f;
        if (diagonalOpening)
            return SurfaceInfoTint(new Vector3(diagonal, diagonal, 0f), SurfaceVertical);
        if (sprite.Wall is null || sprite.ArchitectureDepth is not { } plane)
            return null;
        return (plane.Configuration - 4) switch
        {
            0 => SurfaceInfoTint(Vector3.UnitX, SurfaceVertical),
            1 => SurfaceInfoTint(Vector3.UnitY, SurfaceVertical),
            3 => SurfaceInfoTint(new Vector3(diagonal, diagonal, 0f), SurfaceVertical),
            _ => null,
        };
    }

    private static float? MeshSurfaceKind(LotScene.Mesh mesh)
    {
        if (mesh.Indicator == true)
            return null;
        if (mesh.Roof is { } roof)
            return roof.Part == "gable" ? SurfaceVertical : SurfaceRoof;
        if (mesh.Unlit != true)
            return null;
        if (mesh.FoundationSide is [_, _, < SimsEngine.World.LotFoundation.StepsSide])
            return SurfaceVertical;
        if (mesh.FoundationTop is not null)
            return SurfaceFlat;
        bool flatDepth = mesh.Raised != true && (mesh.Floor is null || (mesh.Floor.Pattern != 65535 && (mesh.Level ?? 1) == 1));
        return mesh.Floor is not null && !flatDepth ? SurfaceFlat : null;
    }

    private unsafe GPUTexture EncodeSurfaceInfo(nint command, GPUTexture sceneDepth, SimsSDL.Core.SceneViewport viewport, Vector2 canvas)
    {
        EventProfiler.RecordPass("host:surfaceInfo", 0);
        uint usage = SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER;
        bool created = false;
        if (_surfaceInfoTexture is null || _surfaceInfoTexture.Width != sceneDepth.Width || _surfaceInfoTexture.Height != sceneDepth.Height)
        {
            Retire(_surfaceInfoTexture);
            _surfaceInfoTexture = GPU.MakeTexture(sceneDepth.Width, sceneDepth.Height, GPUContext.SurfaceInfoFormat, usage);
            created = true;
        }
        GPUTexture target = _surfaceInfoTexture;

        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        LotZoom assetZoom = AssetZoomForScale(scale, EffectiveVisualZoom);
        var cacheKey = (
            Scene?.House ?? 0,
            _sceneRevision,
            _worldShadowSpriteSeq,
            _animationSequence,
            Scene?.CameraOrientation ?? 0,
            ViewLevel,
            RoofsVisible,
            AntiAliasedSprites,
            IsZoomInterpolating,
            assetZoom,
            sceneDepth.Width,
            sceneDepth.Height,
            origin,
            scale,
            canvas);
        if (!created && _surfaceInfoCacheKey == cacheKey)
            return target;

        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = target.Handle,
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
        };
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = (_floorDepth is not null && _drawnDepth is { } drawn && drawn.Width == sceneDepth.Width && drawn.Height == sceneDepth.Height ? drawn : sceneDepth).Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");

        try
        {
            if (Scene is { } scene)
            {
                var scissor = new SDL_Rect { x = 0, y = 0, w = sceneDepth.Width, h = sceneDepth.Height };
                SDL_SetGPUScissor(pass, in scissor);
                DrawSurfaceItems(pass, command, scene, origin, scale, assetZoom, canvas);
            }
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        _surfaceInfoCacheKey = cacheKey;
        return target;
    }

    private unsafe void DrawSurfaceItems(nint pass, nint command, LotScene scene, Vector2 origin, float scale, LotZoom assetZoom, Vector2 canvas)
    {
        float artTexelScale = scale / assetZoom.Factor();
        bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f
            && !IsZoomInterpolating;
        nint artSampler = settledIntegerUi ? GPU.PixelSampler : GPU.Sampler;
        nint spriteSampler = AntiAliasedSprites ? GPU.Sampler : artSampler;
        nint colorSpriteSampler = AntiAliasedSprites && artTexelScale < 0.99f ? GPU.AnisoSampler : spriteSampler;
        float coreAlphaCutoff = scale < 0.14f ? 0.45f : 0.985f;
        float coreModeFlag = SpriteCoreModeFlag;
        nint spritePipeline = GPU.Pipeline(GPUContext.Program.SurfaceInfoSprite, GPUContext.DepthMode.Mesh);
        nint meshPipeline = GPU.Pipeline(GPUContext.Program.SurfaceInfoMesh, GPUContext.DepthMode.Mesh);
        SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
        nint bound = 0;
        nint boundBuffer = 0;

        void Use(nint pipeline)
        {
            if (bound == pipeline)
                return;
            SDL_BindGPUGraphicsPipeline(pass, pipeline);
            bound = pipeline;
        }

        for (int i = 0; i < _drawItems.Count; i++)
        {
            SceneDrawItem item = _drawItems[i];
            if (item.IsSprite)
            {
                if ((uint)item.Index >= (uint)scene.Sprites.Count)
                    continue;
                LotScene.Sprite sprite = scene.Sprites[item.Index];
                if (EffectiveVisualZoom == LotZoom.Far && sprite.HideAtFarZoom == true)
                    continue;
                int texture = sprite.Texture;
                int? depthTexture = sprite.DepthTexture;
                var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
                if (sprite.Image(assetZoom) is { } image)
                {
                    texture = image.Texture;
                    depthTexture = image.DepthTexture;
                    rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
                }
                if (depthTexture is not int dt || (uint)texture >= (uint)_sceneTextures.Count || (uint)dt >= (uint)_sceneTextures.Count)
                    continue;
                bool opening = scene.Textures[texture].DiagonalOpening;
                if (WallSurfaceTint(sprite, opening) is not { } tint) continue;
                var screenRect = new Vector4(origin.X + rect.X * scale, origin.Y + rect.Y * scale, rect.Z * scale, rect.W * scale);
                if (screenRect.X + screenRect.Z < 0f || screenRect.Y + screenRect.W < 0f || screenRect.X >= canvas.X || screenRect.Y >= canvas.Y)
                    continue;
                nint t0 = _sceneTextures[texture].Handle;
                nint t1 = _sceneTextures[dt].Handle;
                if (t0 == 0 || t1 == 0)
                    continue;

                Use(spritePipeline);
                bindings[0] = new SDL_GPUTextureSamplerBinding { texture = t0, sampler = colorSpriteSampler };
                bindings[1] = new SDL_GPUTextureSamplerBinding { texture = t1, sampler = GPU.PixelSampler };
                SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
                var quad = new Quad(screenRect, canvas, sprite.Flip)
                {
                    DepthInterval = new Vector4(sprite.DepthNear ?? 0f, sprite.DepthFar ?? 0f, coreAlphaCutoff, coreModeFlag),
                    Tint = tint,
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
                if (opening && scale >= 0.14f)
                {
                    quad.DepthInterval = quad.DepthInterval with { Z = -0.985f, W = SpriteFringeModeFlag };
                    SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                    SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
                }
                continue;
            }

            int index = item.Index;
            if (scene.Meshes is null || index >= scene.Meshes.Count || index >= _meshSlices.Count || _meshSlices[index] is not { } slice)
                continue;
            LotScene.Mesh mesh = scene.Meshes[index];
            if (MeshSurfaceKind(mesh) is not float kind)
                continue;
            int meshTexIdx = mesh.TextureFor(assetZoom);
            if ((uint)meshTexIdx >= (uint)_sceneTextures.Count || slice.Buffer.Handle == 0)
                continue;
            GPUTexture tex = _sceneTextures[meshTexIdx];
            if (tex.Handle == 0 || tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
                continue;

            Use(meshPipeline);
            var binding = new SDL_GPUTextureSamplerBinding { texture = tex.Handle, sampler = GPU.Sampler };
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
            if (boundBuffer != slice.Buffer.Handle)
            {
                boundBuffer = slice.Buffer.Handle;
                nint handle = boundBuffer;
                SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
            }
            var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
            {
                Tint = new Vector4(0f, 0f, 0f, kind),
                DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(slice.FirstVertex), 0f, 0f, 0f),
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, slice.VertexCount, 1, 0, 0);
        }
    }

    private unsafe void EncodeDepthCopy(nint command, GPUTexture source, GPUTexture target)
    {
        string shaderBase = Path.Combine(GPUContext.ResolvedShaderDirectory ?? string.Empty, "frameDepthCopy.frag");
        nint pipeline = GPU.FullscreenDepthCopyPipeline(shaderBase, target.SampleCount);
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = target.Handle,
            load_op = SDL_GPU_LOADOP_DONT_CARE,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        nint pass = SDL_BeginGPURenderPass(command, null, 0, &depthTarget);
        if (pass == 0)
        {
            throw new SDLError("SDL_BeginGPURenderPass");
        }

        try
        {
            SDL_BindGPUGraphicsPipeline(pass, pipeline);
            var binding = new SDL_GPUTextureSamplerBinding { texture = source.Handle, sampler = GPU.PixelSampler };
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
            SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
    }

    private unsafe void RestoreFloorDepth(nint command, GPUTexture depth, SimsSDL.Core.SceneViewport viewport, Vector2 canvas)
    {
        EventProfiler.RecordPass("host:restoreFloorDepth", 0);
        var lawn = TerrainDetail > 0 && EffectiveVisualZoom == LotZoom.Near ? _terrainBuffer : null;
        if (_floorDepth is null && lawn is null)
            return;
        if (_drawnDepth is null || _drawnDepth.Width != depth.Width || _drawnDepth.Height != depth.Height)
        {
            Retire(_drawnDepth);
            _drawnDepth = GPU.MakeTexture(depth.Width, depth.Height, GPUContext.DepthFormat,
                SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }
        EncodeDepthCopy(command, depth, _drawnDepth);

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
            var binding = new SDL_GPUTextureSamplerBinding { texture = _drawnDepth.Handle, sampler = GPU.PixelSampler };
            var rect = new Vector4(viewport.Origin.X, viewport.Origin.Y, viewport.Scale, viewport.Scale);
            if (lawn is not null)
            {
                SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.GrassDepthReset, GPUContext.DepthMode.DepthReset));
                SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
                nint terrain = lawn.Handle;
                SDL_BindGPUVertexStorageBuffers(pass, 0, &terrain, 1);
                var ground = new Quad(rect, canvas);
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&ground), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, (uint)lawn.Count, 1, 0, 0);
            }
            if (_floorDepth is not { } floor || floor.Slice.Buffer.Handle == 0)
                return;
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.FloorDepth, GPUContext.DepthMode.Mesh));
            SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
            nint buffer = floor.Slice.Buffer.Handle;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &buffer, 1);
            var transform = new Quad(rect, canvas)
            {
                Tint = new Vector4(SimsSimulation.SceneDepth.FloorBias, 0f, 0f, 0f),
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
}
