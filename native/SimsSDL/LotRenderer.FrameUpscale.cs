using System.Runtime.InteropServices;
using SimsNative.Plugins;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private const float FrameUpscaleMinFactor = 1.1f;
    private const float FrameUpscaleSharpnessStops = 0.25f;
    private const float FrameUpscaleDepthTolerance = 6e-4f;
    private const float FrameUpscaleEdgeTightening = 2f;
    private const float FrameUpscaleDepthStep = 0.0155f / 255f;
    private const float FrameUpscaleCreaseSlopeChange = 1f;
    private const float FrameUpscaleCreaseFitError = 0.5f;

    private GPUTexture? _frameUpscaleColor;
    private GPUTexture? _frameUpscaleDepth;
    private GPUTexture? _frameUpscaleFace;
    private GPUTexture? _frameUpscaleEasu;
    private GPUTexture? _frameUpscaleLayer;
    private (float Factor, Vector2 Canvas)? _frameUpscale;
    private bool _excludeFrameUpscaleLayer;

    public bool FsrFrameUpscaling { get; set; }

    private float FrameUpscaleFactor(Vector2 canvas, bool previewing)
    {
        if (!FsrFrameUpscaling || !AntiAliasedSprites || !DrawsLot || previewing || _frameUpscale is not null
            || Scene?.CensorRects is { Count: > 0 } || Viewport(canvas) is not { } viewport)
        {
            return 1f;
        }

        float artTexelScale = viewport.Scale / AssetZoomForScale(viewport.Scale, EffectiveVisualZoom).Factor();
        return artTexelScale >= FrameUpscaleMinFactor ? artTexelScale : 1f;
    }

    private SceneViewport? DownscaledViewport(SceneViewport? full)
    {
        if (_frameUpscale is not { } upscale || full is not { } viewport)
        {
            return full;
        }

        Vector2 origin = viewport.Origin / upscale.Factor;
        return new SceneViewport(
            viewport.Size / upscale.Factor,
            viewport.Scale / upscale.Factor,
            new Vector2(MathF.Round(origin.X), MathF.Round(origin.Y)));
    }

    private bool TryEncodeUpscaledFrame(
        nint command,
        GPUTexture color,
        GPUTexture depth,
        GPUTexture? msaaColor,
        GPUTexture? msaaDepth,
        Vector2 canvas,
        bool previewing)
    {
        float factor = FrameUpscaleFactor(canvas, previewing);
        if (factor <= 1f || Viewport(canvas) is not { } viewport)
        {
            return false;
        }

        UpdateAmbientMaps(canvas, command);
        EnsureFrameUpscaleTargets(
            (int)MathF.Ceiling(canvas.X / FrameUpscaleMinFactor) + 2,
            (int)MathF.Ceiling(canvas.Y / FrameUpscaleMinFactor) + 2,
            color.Width,
            color.Height);
        bool layered = !HasActiveRenderPasses
            && msaaColor is not null
            && msaaDepth is not null
            && msaaColor.Width == color.Width
            && msaaColor.Height == color.Height
            && msaaDepth.Width == color.Width
            && msaaDepth.Height == color.Height
            && msaaColor.SampleCount > SDL_GPU_SAMPLECOUNT_1
            && msaaColor.SampleCount == msaaDepth.SampleCount;
        Vector2 sourceOffset;
        _excludeFrameUpscaleLayer = true;
        try
        {
            sourceOffset = EncodeFrameUpscaleBase(command, canvas, factor, viewport);
            nint depthPass = BeginPass(command, color, depth, clearColor: true);
            try
            {
                EncodeLot(depthPass, command, canvas, SDL_GPU_SAMPLECOUNT_1, deferTranslucentAvatars: true, depthOnly: true);
            }
            finally
            {
                SDL_EndGPURenderPass(depthPass);
            }
        }
        finally
        {
            _excludeFrameUpscaleLayer = false;
        }

        var easuParams = new FrameUpscaleParams
        {
            Map = new Vector4(1f / factor, 1f / factor, sourceOffset.X, sourceOffset.Y),
            Depth = new Vector4(FrameUpscaleDepthTolerance, FrameUpscaleEdgeTightening, 0f, 0f),
            Face = new Vector4(FrameUpscaleCreaseSlopeChange, FrameUpscaleCreaseFitError, FrameUpscaleDepthStep, 0f),
        };
        EncodeFullscreenPass(command, "faceFit.frag", _frameUpscaleDepth!, _frameUpscaleFace!, new Vector4(FrameUpscaleDepthStep, 0f, 0f, 0f));
        EncodeFullscreenPass(command, "fsrEasu.frag", [_frameUpscaleColor!, _frameUpscaleDepth!, _frameUpscaleFace!], _frameUpscaleEasu!, easuParams);
        var rcasParams = new Vector4(MathF.Pow(2f, -FrameUpscaleSharpnessStops), 0f, 0f, 0f);
        EncodeFullscreenPass(command, "fsrRcas.frag", _frameUpscaleEasu!, color, rcasParams);
        GPUBuffer? overlayBatchBuffer = PrepareOverlayBatch(command, Overlay.Count);
        if (layered)
        {
            EncodeDepthCopy(command, depth, msaaDepth!);
            EncodeMultisampledCharacterLayer(command, color, msaaColor!, msaaDepth!, viewport, canvas);
        }

        nint pass = 0;
        try
        {
            if (layered)
            {
                pass = BeginPass(command, color, depth, clearColor: false, discardDepth: true);
            }
            else
            {
                pass = BeginPass(command, color, depth, clearColor: false, clearDepth: false);
                EncodeOpaqueCharacters(pass, command, viewport, canvas, SDL_GPU_SAMPLECOUNT_1);
                if (HasActiveRenderPasses)
                {
                    SDL_EndGPURenderPass(pass);
                    pass = 0;
                    EncodePluginRenderStages(command, color, depth, viewport, canvas);
                    pass = BeginPass(command, color, depth, clearColor: false, clearDepth: false);
                }

                EncodeTranslucentAvatars(pass, command, canvas, SDL_GPU_SAMPLECOUNT_1);
                EncodePostAmbientOverlaySprites(pass, command, viewport, canvas, SDL_GPU_SAMPLECOUNT_1);
            }

            EncodeOverlayRuns(0, overlayBatchBuffer, pass, command, canvas, SDL_GPU_SAMPLECOUNT_1);
        }
        finally
        {
            if (pass != 0)
            {
                SDL_EndGPURenderPass(pass);
            }
        }

        return true;
    }

    private Vector2 EncodeFrameUpscaleBase(nint command, Vector2 canvas, float factor, SceneViewport fullViewport)
    {
        var lowCanvas = new Vector2(MathF.Ceiling(canvas.X / factor) + 2f, MathF.Ceiling(canvas.Y / factor) + 2f);
        _frameUpscale = (factor, canvas);
        nint pass = 0;
        try
        {
            Vector2 lowOrigin = Viewport(lowCanvas)!.Value.Origin;
            pass = BeginPass(command, _frameUpscaleColor!, _frameUpscaleDepth!, clearColor: true);
            var gpuViewport = new SDL_GPUViewport { w = lowCanvas.X, h = lowCanvas.Y, max_depth = 1f };
            SDL_SetGPUViewport(pass, in gpuViewport);
            EncodeLot(pass, command, lowCanvas, SDL_GPU_SAMPLECOUNT_1, deferTranslucentAvatars: true);
            return lowOrigin - fullViewport.Origin / factor;
        }
        finally
        {
            if (pass != 0)
            {
                SDL_EndGPURenderPass(pass);
            }

            _frameUpscale = null;
        }
    }

    private unsafe void EncodeMultisampledCharacterLayer(
        nint command,
        GPUTexture color,
        GPUTexture msaaColor,
        GPUTexture msaaDepth,
        SceneViewport viewport,
        Vector2 canvas)
    {
        if (_frameUpscaleLayer is null || _frameUpscaleLayer.Width != color.Width || _frameUpscaleLayer.Height != color.Height)
        {
            Retire(_frameUpscaleLayer);
            _frameUpscaleLayer = GPU.MakeTexture(
                color.Width,
                color.Height,
                GPUContext.ColorFormat,
                SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }

        int samples = msaaColor.SampleCount;
        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = msaaColor.Handle,
            clear_color = new SDL_FColor(),
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_RESOLVE,
            resolve_texture = _frameUpscaleLayer.Handle,
        };
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = msaaDepth.Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_DONT_CARE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &depthTarget);
        if (pass == 0)
        {
            throw new SDLError("SDL_BeginGPURenderPass");
        }

        try
        {
            EncodeOpaqueCharacters(pass, command, viewport, canvas, samples);
            EncodeTranslucentAvatars(pass, command, canvas, samples);
            EncodePostAmbientOverlaySprites(pass, command, viewport, canvas, samples);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        EncodeFullscreenPass(command, "frameComposite.frag", _frameUpscaleLayer, color, Vector4.Zero, PluginBlendMode.AlphaPremultiplied);
    }

    private unsafe void EncodeOpaqueCharacters(nint pass, nint command, SceneViewport viewport, Vector2 canvas, int sampleCount)
    {
        if (Scene is not { Meshes.Count: > 0 } scene)
        {
            return;
        }

        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        LotZoom assetZoom = AssetZoomForScale(scale, EffectiveVisualZoom);
        SimsSDL.Core.SceneLighting? lighting = ActiveLighting(scene);
        IReadOnlyDictionary<string, float>? blackboard = PluginEffectsActive ? ClientPlugins?.Blackboard : null;
        float Bb(string key, float fallback = 0f) =>
            blackboard is not null && blackboard.TryGetValue(key, out float v) ? v : fallback;
        Vector3 currentSun = SunOverride ?? new Vector3(Bb("lighting.sunUp", 1f), Bb("lighting.sunToward"), Bb("lighting.sunRight"));
        Vector3 roofSunDir = ResolveRoofSunDirection(SuppressVanillaLightingActive, currentSun, Bb("lighting.nightGlow"));
        float uvX = CharacterDetail == 0 ? 1f : 0f;

        nint pipeline = GPU.Pipeline(GPUContext.Program.Avatar, GPUContext.DepthMode.Mesh, sampleCount);
        if (pipeline == 0)
        {
            return;
        }

        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        nint boundTexture = 0;
        nint boundBuffer = 0;
        for (int i = 0; i < _drawItems.Count; i++)
        {
            SceneDrawItem item = _drawItems[i];
            if (item.IsSprite || (uint)item.Index >= (uint)scene.Meshes.Count || (uint)item.Index >= (uint)_meshSlices.Count
                || _meshSlices[item.Index] is not { } slice || slice.Buffer.Handle == nint.Zero)
            {
                continue;
            }

            LotScene.Mesh mesh = scene.Meshes[item.Index];
            if (!IsOpaqueCharacterMesh(mesh))
            {
                continue;
            }

            int textureIndex = mesh.TextureFor(assetZoom);
            if ((uint)textureIndex >= (uint)_sceneTextures.Count)
            {
                continue;
            }

            GPUTexture texture = _sceneTextures[textureIndex];
            if (texture.Handle == nint.Zero || texture.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
            {
                continue;
            }

            if (texture.Handle != boundTexture)
            {
                var binding = new SDL_GPUTextureSamplerBinding { texture = texture.Handle, sampler = GPU.AnisoSampler };
                SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
                boundTexture = texture.Handle;
            }

            if (slice.Buffer.Handle != boundBuffer)
            {
                nint handle = slice.Buffer.Handle;
                SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
                boundBuffer = handle;
            }

            Vector4 tint = EffectiveRoomTint(lighting, mesh.Room);
            if (mesh.Tint is { Count: 4 } meshTint)
            {
                tint *= new Vector4(meshTint[0], meshTint[1], meshTint[2], meshTint[3]);
            }

            bool outside = mesh.Room is not int room || lighting is null || room < 0 || room >= lighting.Rooms.Count || lighting.Rooms[room].Outside;
            Vector3 sunDir = SuppressVanillaLightingActive ? (outside ? roofSunDir : Vector3.UnitY) : Vector3.Zero;
            var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
            {
                Tint = tint,
                DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(slice.FirstVertex), 0f, 0f, 0f),
                UvRect = new Vector4(uvX, sunDir.X, sunDir.Y, sunDir.Z),
            };
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
            SDL_DrawGPUPrimitives(pass, slice.VertexCount, 1, 0, 0);
        }
    }

    private void EnsureFrameUpscaleTargets(int lowWidth, int lowHeight, int fullWidth, int fullHeight)
    {
        if (_frameUpscaleColor is null || _frameUpscaleColor.Width != lowWidth || _frameUpscaleColor.Height != lowHeight)
        {
            Retire(_frameUpscaleColor);
            Retire(_frameUpscaleDepth);
            Retire(_frameUpscaleFace);
            _frameUpscaleColor = GPU.MakeTexture(
                lowWidth,
                lowHeight,
                GPUContext.ColorFormat,
                SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
            _frameUpscaleDepth = GPU.MakeTexture(
                lowWidth,
                lowHeight,
                GPUContext.DepthFormat,
                SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
            _frameUpscaleFace = GPU.MakeTexture(
                lowWidth,
                lowHeight,
                GPUContext.LiftFormat,
                SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }

        if (_frameUpscaleEasu is null || _frameUpscaleEasu.Width != fullWidth || _frameUpscaleEasu.Height != fullHeight)
        {
            Retire(_frameUpscaleEasu);
            _frameUpscaleEasu = GPU.MakeTexture(
                fullWidth,
                fullHeight,
                GPUContext.ColorFormat,
                SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FrameUpscaleParams
    {
        public Vector4 Map;
        public Vector4 Depth;
        public Vector4 Face;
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

    private void EncodeFullscreenPass(
        nint command,
        string fragment,
        GPUTexture source,
        GPUTexture target,
        Vector4 parameters,
        PluginBlendMode blendMode = PluginBlendMode.Opaque) =>
        EncodeFullscreenPass(command, fragment, [source], target, parameters, blendMode);

    private unsafe void EncodeFullscreenPass<TParams>(
        nint command,
        string fragment,
        ReadOnlySpan<GPUTexture> sources,
        GPUTexture target,
        TParams parameters,
        PluginBlendMode blendMode = PluginBlendMode.Opaque)
        where TParams : unmanaged
    {
        string shaderBase = Path.Combine(GPUContext.ResolvedShaderDirectory ?? string.Empty, fragment);
        nint pipeline = GPU.FullscreenPluginPipeline(shaderBase, target.Format, blendMode);
        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = target.Handle,
            load_op = blendMode == PluginBlendMode.Opaque ? SDL_GPU_LOADOP_DONT_CARE : SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
        };
        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, null);
        if (pass == 0)
        {
            throw new SDLError("SDL_BeginGPURenderPass");
        }

        try
        {
            SDL_BindGPUGraphicsPipeline(pass, pipeline);
            SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                bindings[i] = new SDL_GPUTextureSamplerBinding { texture = sources[i].Handle, sampler = GPU.PixelSampler };
            }

            SDL_BindGPUFragmentSamplers(pass, 0, bindings, (uint)sources.Length);
            SDL_PushGPUFragmentUniformData(command, 0, (nint)(&parameters), (uint)sizeof(TParams));
            SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
    }
}
