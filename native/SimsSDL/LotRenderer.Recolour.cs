using SimsSimulation;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private readonly Dictionary<int, GPUTexture> _finishTextures = [];
    private HashSet<int> _finishParts = [];
    private (long Revision, int Id, LotZoom Zoom, UInt128 Paint)? _finishPreview;

    internal void ClearFinishPreview()
    {
        if (_finishPreview is null) return;
        foreach (var texture in _finishTextures.Values) Retire(texture);
        _finishTextures.Clear();
        _finishParts = [];
        _finishPreview = null;
    }

    internal int? SampleMaterial(string file, int pixel) =>
        _textureIndexByFile.TryGetValue(file, out int index) && Scene is { } scene && (uint)index < scene.Textures.Count
            ? scene.Textures[index].Finish?.Sample(pixel) : null;

    internal void PreviewFinish(int id, HashSet<int> parts, int? slot, int colour, Vector2 canvas)
    {
        if (Scene is not { } scene || Viewport(canvas) is not { } viewport)
        {
            ClearFinishPreview();
            return;
        }
        var zoom = AssetZoomForScale(viewport.Scale, EffectiveVisualZoom);
        var key = (_sceneRevision, id, zoom, MaterialFinish.Paint(0, colour, slot));
        if (_finishPreview == key) return;
        ClearFinishPreview();
        _finishPreview = key;
        _finishParts = parts;
        var indices = new List<int>();
        var uploads = new List<(int Width, int Height, bool Depth8, byte[] Pixels)>();
        foreach (var sprite in scene.Sprites)
        {
            if (sprite.ObjectID is not { } part || !parts.Contains(part)) continue;
            int index = sprite.Image(zoom)?.Texture ?? sprite.Texture;
            var image = scene.Textures[index];
            if (image.Finish is not { } finish || indices.Contains(index)) continue;
            UInt128 paint = finish.Choose(finish.Current, colour, slot);
            if (paint == finish.Current) continue;
            indices.Add(index);
            uploads.Add(PrepareUpload(image, finish.Render(paint)));
        }
        if (uploads.Count == 0) return;
        var textures = GPU.UploadTextures(uploads);
        for (int i = 0; i < indices.Count; i++) _finishTextures[indices[i]] = textures[i];
    }
}
