using System.Numerics;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    public IReadOnlySet<int> HighlightedObjects { get; set; } = new HashSet<int>();

    private readonly record struct HighlightSurface(GPUTexture? Color, GPUTexture? Mask);

    // Runs after lighting: Sims.exe draws a highlighted object from an unlit palette, whatever the room's light.
    private unsafe void EncodeHighlight(nint pass, nint command, Vector2 canvas, int sampleCount, HighlightSurface surface = default)
    {
        if (HighlightedObjects.Count == 0 || Scene is not { } scene || Viewport(canvas) is not { } viewport)
            return;

        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        LotZoom assetZoom = AssetZoomForScale(scale, EffectiveVisualZoom);
        float artTexelScale = scale / assetZoom.Factor();
        bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f
            && !IsZoomInterpolating;
        nint colorSampler = !AntiAliasedSprites
            ? (settledIntegerUi ? GPU.PixelSampler : GPU.Sampler)
            : (artTexelScale < 0.99f ? GPU.AnisoSampler : GPU.Sampler);
        bool far = scale < 0.14f;
        nint spritePipeline = GPU.Pipeline(GPUContext.Program.HighlightSprite, GPUContext.DepthMode.MeshEdge, sampleCount);
        nint meshPipeline = GPU.Pipeline(GPUContext.Program.Avatar, GPUContext.DepthMode.MeshEdge, sampleCount);
        SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[4];
        bindings[2] = new SDL_GPUTextureSamplerBinding { texture = (surface.Color ?? EmptyTransparent()).Handle, sampler = GPU.PixelSampler };
        bindings[3] = new SDL_GPUTextureSamplerBinding { texture = (surface.Mask ?? EmptyTransparent()).Handle, sampler = GPU.PixelSampler };
        var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
        SDL_SetGPUScissor(pass, in scissor);

        foreach (SceneDrawItem item in _drawItems)
        {
            if (item.IsSprite)
            {
                if ((uint)item.Index >= (uint)scene.Sprites.Count)
                    continue;
                LotScene.Sprite sprite = scene.Sprites[item.Index];
                if (sprite.ObjectID is not { } id || !HighlightedObjects.Contains(id) || sprite.Wall is not null || sprite.Junction is not null)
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
                if (depthTexture is not int depth || (uint)texture >= (uint)_sceneTextures.Count || (uint)depth >= (uint)_sceneTextures.Count)
                    continue;

                bindings[0] = new SDL_GPUTextureSamplerBinding { texture = _sceneTextures[texture].Handle, sampler = colorSampler };
                bindings[1] = new SDL_GPUTextureSamplerBinding { texture = _sceneTextures[depth].Handle, sampler = GPU.PixelSampler };
                if (bindings[0].texture == nint.Zero || bindings[1].texture == nint.Zero)
                    continue;
                SDL_BindGPUGraphicsPipeline(pass, spritePipeline);
                SDL_BindGPUFragmentSamplers(pass, 0, bindings, 4);

                bool pointSample = scene.Textures[texture].PointSample;
                var screenRect = SpritePlacement(sprite, rect, origin, scale, true, out _, out float slope);
                if (pointSample) screenRect += PointSampleOffset;
                var quad = new Quad(screenRect, canvas, sprite.Flip)
                {
                    Tint = SpriteTint(Vector4.One, slope),
                    DepthInterval = new Vector4(sprite.DepthNear ?? 0f, sprite.DepthFar ?? 0f, far ? 0.45f : 0.985f, pointSample ? 0f : SpriteCoreModeFlag),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
                if (far)
                    continue;

                quad.DepthInterval.W = pointSample ? -1f : SpriteFringeModeFlag;
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
            }
            else
            {
                if (scene.Meshes is null || (uint)item.Index >= (uint)scene.Meshes.Count || (uint)item.Index >= (uint)_meshSlices.Count
                    || _meshSlices[item.Index] is not { } slice || slice.Buffer.Handle == nint.Zero)
                    continue;
                LotScene.Mesh mesh = scene.Meshes[item.Index];
                if (!HighlightedObjects.Contains(mesh.ObjectID) || mesh.Unlit == true || mesh.Indicator == true
                    || mesh.Floor is not null || mesh.Roof is not null || IsTranslucentAvatarMesh(mesh))
                    continue;
                int texture = mesh.TextureFor(assetZoom);
                if ((uint)texture >= (uint)_sceneTextures.Count || _sceneTextures[texture].Handle == nint.Zero)
                    continue;

                nint buffer = slice.Buffer.Handle;
                bindings[0] = new SDL_GPUTextureSamplerBinding { texture = _sceneTextures[texture].Handle, sampler = GPU.AnisoSampler };
                SDL_BindGPUGraphicsPipeline(pass, meshPipeline);
                SDL_BindGPUFragmentSamplers(pass, 0, bindings, 1);
                SDL_BindGPUVertexStorageBuffers(pass, 0, &buffer, 1);
                var quad = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
                {
                    Tint = mesh.Tint is { Count: 4 } tint ? new Vector4(tint[0], tint[1], tint[2], tint[3]) : Vector4.One,
                    UvRect = new Vector4(CharacterDetail == 0 ? 1f : 0f, 0f, 0f, 0f),
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(slice.FirstVertex), 0f, 0f, 0f),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, slice.VertexCount, 1, 0, 0);
            }
        }
    }
}
