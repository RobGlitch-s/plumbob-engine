using System.Numerics;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private const int SpriteAtlasPageSize = 4096;
    private const int SpriteAtlasMaxPages = 4;
    private const int SpriteAtlasMaxSide = 1024;
    private const int SpriteAtlasBatchCapacity = 63;
    private const int SpriteAtlasBatchHeader = 1;
    private const int SpriteAtlasInstanceVectors = 4;

    private readonly record struct SpriteAtlasSlot(int Page, int X, int Y, bool Uploaded = false, ulong UploadFrame = 0, nint UploadCommand = 0);

    private sealed class SpriteAtlasPage(GPUTexture color, GPUTexture depth)
    {
        public GPUTexture Color { get; } = color;
        public GPUTexture Depth { get; } = depth;
        public List<(int Y, int Height, int X)> Shelves { get; } = [];
        public int Top { get; set; }

        public void Reset()
        {
            Shelves.Clear();
            Top = 0;
        }

        public bool TryAllocate(int width, int height, out int x, out int y)
        {
            for (int i = 0; i < Shelves.Count; i++)
            {
                (int shelfY, int shelfHeight, int shelfX) = Shelves[i];
                if (height <= shelfHeight && height * 4 >= shelfHeight * 3 && shelfX + width <= SpriteAtlasPageSize)
                {
                    Shelves[i] = (shelfY, shelfHeight, shelfX + width);
                    x = shelfX;
                    y = shelfY;
                    return true;
                }
            }

            if (Top + height <= SpriteAtlasPageSize)
            {
                Shelves.Add((Top, height, width));
                x = 0;
                y = Top;
                Top += height;
                return true;
            }

            x = 0;
            y = 0;
            return false;
        }
    }

    private readonly List<SpriteAtlasPage> _spriteAtlasPages = [];
    private readonly Dictionary<(GPUTexture Color, GPUTexture Depth), SpriteAtlasSlot> _spriteAtlasSlots = [];
    private readonly List<(GPUTexture Color, GPUTexture Depth)> _spriteAtlasPending = [];
    private bool _spriteAtlasFull;
    private readonly Vector4[] _spriteAtlasBatch = new Vector4[SpriteAtlasBatchHeader + SpriteAtlasBatchCapacity * SpriteAtlasInstanceVectors];
    private readonly Vector4[] _spriteAtlasEdgeBatch = new Vector4[SpriteAtlasBatchHeader + SpriteAtlasBatchCapacity * SpriteAtlasInstanceVectors];
    private readonly Vector4[] _spriteAtlasBatchRects = new Vector4[SpriteAtlasBatchCapacity];

    private bool TryGetSpriteAtlasSlot(nint command, GPUTexture color, GPUTexture depth, out SpriteAtlasSlot slot)
    {
        if (_spriteAtlasSlots.TryGetValue((color, depth), out slot))
        {
            return slot.Uploaded && (slot.UploadFrame < _frameCounter || slot.UploadCommand == command);
        }

        if (_spriteAtlasFull ||
            color.Width != depth.Width || color.Height != depth.Height ||
            color.Width > SpriteAtlasMaxSide || color.Height > SpriteAtlasMaxSide ||
            color.Format != GPUContext.ColorFormat || depth.Format != SDL_GPU_TEXTUREFORMAT_R8_UNORM ||
            color.SampleCount != SDL_GPU_SAMPLECOUNT_1)
        {
            return false;
        }

        int page = 0;
        int x = 0;
        int y = 0;
        while (page < _spriteAtlasPages.Count && !_spriteAtlasPages[page].TryAllocate(color.Width, color.Height, out x, out y))
        {
            page++;
        }

        if (page == _spriteAtlasPages.Count)
        {
            if (page == SpriteAtlasMaxPages)
            {
                _spriteAtlasFull = true;
                return false;
            }

            uint usage = SDL_GPU_TEXTUREUSAGE_SAMPLER;
            var added = new SpriteAtlasPage(
                GPU.MakeTexture(SpriteAtlasPageSize, SpriteAtlasPageSize, GPUContext.ColorFormat, usage),
                GPU.MakeTexture(SpriteAtlasPageSize, SpriteAtlasPageSize, SDL_GPU_TEXTUREFORMAT_R8_UNORM, usage));
            _spriteAtlasPages.Add(added);
            added.TryAllocate(color.Width, color.Height, out x, out y);
        }

        _spriteAtlasSlots[(color, depth)] = new SpriteAtlasSlot(page, x, y);
        _spriteAtlasPending.Add((color, depth));
        return false;
    }

    private unsafe void UploadSpriteAtlas(nint command)
    {
        if (_spriteAtlasFull)
        {
            _spriteAtlasFull = false;
            _spriteAtlasSlots.Clear();
            _spriteAtlasPending.Clear();
            foreach (SpriteAtlasPage page in _spriteAtlasPages)
            {
                page.Reset();
            }

            return;
        }

        if (_spriteAtlasPending.Count == 0)
        {
            return;
        }

        nint copy = SDL_BeginGPUCopyPass(command);
        if (copy == 0)
        {
            throw new SDLError("SDL_BeginGPUCopyPass");
        }

        try
        {
            foreach ((GPUTexture color, GPUTexture depth) in _spriteAtlasPending)
            {
                SpriteAtlasSlot slot = _spriteAtlasSlots[(color, depth)];
                nint colorHandle = color.Handle;
                nint depthHandle = depth.Handle;
                if (colorHandle == nint.Zero || depthHandle == nint.Zero)
                {
                    _spriteAtlasSlots.Remove((color, depth));
                    continue;
                }

                SpriteAtlasPage page = _spriteAtlasPages[slot.Page];
                var colorTo = new SDL_GPUTextureLocation { texture = page.Color.Handle, x = (uint)slot.X, y = (uint)slot.Y };
                var depthTo = new SDL_GPUTextureLocation { texture = page.Depth.Handle, x = (uint)slot.X, y = (uint)slot.Y };
                SDL_CopyGPUTextureToTexture(copy, new SDL_GPUTextureLocation { texture = colorHandle }, in colorTo, (uint)color.Width, (uint)color.Height, 1, false);
                SDL_CopyGPUTextureToTexture(copy, new SDL_GPUTextureLocation { texture = depthHandle }, in depthTo, (uint)depth.Width, (uint)depth.Height, 1, false);
                _spriteAtlasSlots[(color, depth)] = slot with { Uploaded = true, UploadFrame = _frameCounter, UploadCommand = command };
            }
        }
        finally
        {
            SDL_EndGPUCopyPass(copy);
        }

        _spriteAtlasPending.Clear();
    }
}
