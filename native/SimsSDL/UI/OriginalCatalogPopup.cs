using System.Diagnostics;
using System.Numerics;
using SimsSDL;

namespace SimsSDL.UI;

public sealed partial class OriginalCatalogPopup
{
    public sealed class Item : IEquatable<Item>
    {
        internal uint? BuyGuid { get; init; }
        public string Name { get; }
        public int Price { get; }
        public string Description { get; }
        public IReadOnlyList<string> Ratings { get; }
        public string? Pack { get; }
        public bool IsFloorPreview { get; set; }

        public Item(
            string name,
            int price,
            string description,
            IReadOnlyList<string> ratings,
            bool isFloorPreview = false,
            string? pack = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Price = price;
            Description = description ?? throw new ArgumentNullException(nameof(description));
            Ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
            Pack = pack;
            IsFloorPreview = isFloorPreview;
        }

        public bool Equals(Item? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return BuyGuid == other.BuyGuid && string.Equals(Name, other.Name, StringComparison.Ordinal)
                && Price == other.Price
                && string.Equals(Description, other.Description, StringComparison.Ordinal)
                && IsFloorPreview == other.IsFloorPreview
                && string.Equals(Pack, other.Pack, StringComparison.Ordinal)
                && Ratings.SequenceEqual(other.Ratings, StringComparer.Ordinal);
        }

        public override bool Equals(object? obj) => Equals(obj as Item);

        public override int GetHashCode()
        {
            var hc = new HashCode();
            hc.Add(BuyGuid);
            hc.Add(Name, StringComparer.Ordinal);
            hc.Add(Price);
            hc.Add(Description, StringComparer.Ordinal);
            hc.Add(IsFloorPreview);
            hc.Add(Pack, StringComparer.Ordinal);
            foreach (string rating in Ratings)
            {
                hc.Add(rating, StringComparer.Ordinal);
            }
            return hc.ToHashCode();
        }

        public static bool operator ==(Item? left, Item? right) => Equals(left, right);
        public static bool operator !=(Item? left, Item? right) => !Equals(left, right);
    }

    private const double TextLeft = 178;
    private readonly OriginalGameplayOverlay.Image _popupTiles;
    private readonly OriginalGameplayOverlay.Image _redPixel;
    private readonly SimsBitmapFont _placementFont;
    private readonly SimsBitmapFont _titleFont;
    private readonly SimsBitmapFont _bodyFont;
    private readonly UIDevice _device;

    private OriginalGameplayOverlay.Image? _placementErrorImage;
    private CGPoint _placementErrorPoint = CGPoint.Zero;
    private OriginalGameplayOverlay.Part? _thumbnail;
    private Item? _item;
    private double? _anchorMidX;
    private double? _hoverStartedAt;
    private double? _popupOpenedAt;
    private bool _quickTips = true;
    private Item? _cachedItem;
    private OriginalGameplayOverlay.Image? _titleImage;
    private OriginalGameplayOverlay.Image[] _descriptionImages = [];
    private OriginalGameplayOverlay.Image[] _ratingImages = [];

    public string? PlacementErrorText { get; private set; }

    public bool QuickTips
    {
        get => _quickTips;
        set
        {
            if (_quickTips != value)
            {
                _quickTips = value;
                _hoverStartedAt = null;
                _popupOpenedAt = null;
            }
        }
    }

    public bool InterfaceEffects { get; set; } = true;

    public static string Text(string name, int price, string description)
    {
        string header = price < 1 ? name : $"{name} -- ${price}";
        return $"{header}\n{description}";
    }

    public OriginalCatalogPopup(GameContent content, UIDevice device)
    {
        ArgumentNullException.ThrowIfNull(content);
        _device = device;
        _placementFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_07.ffn"));
        _titleFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        _bodyFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_08.ffn"));
        var bitmap = new SimsBitmap(content.Read(ClassicUi.PopupResource));
        _popupTiles = OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
        _redPixel = OriginalGameplayOverlay.CreateImage(device, 1, 1, [255, 0, 0, 255]);
    }

    public bool IsVisible => _item is not null && DelayElapsed;

    public void ClearTextCaches()
    {
        _finishLabels.Clear();
        _cachedItem = null;
        _titleImage = null;
        _descriptionImages = [];
        _ratingImages = [];
        _placementErrorImage = null;
    }

    public bool IsFullyOpen
    {
        get
        {
            if (!IsVisible)
            {
                return false;
            }
            if (!InterfaceEffects || _popupOpenedAt is not { } opened)
            {
                return true;
            }
            return MonotonicNow() - opened >= 0.25;
        }
    }

    private bool DelayElapsed =>
        Finishes != null && HoldingFinish || _hoverStartedAt is { } started && MonotonicNow() - started >= (_quickTips ? 0.0 : 0.750);

    public void Hover(Item? next, OriginalGameplayOverlay.Part? thumbnail = null, double? anchorMidX = null)
    {
        if (next == null) Finishes = null;
        if (Finishes != null && HoldingFinish && _popupOpenedAt > MonotonicNow()) _popupOpenedAt = MonotonicNow();
        if (_item == next && SameThumbnail(_thumbnail, thumbnail))
        {
            _anchorMidX = next is null ? null : anchorMidX;
            return;
        }

        bool wasVisible = _item is not null && DelayElapsed;
        _thumbnail = thumbnail;
        _item = next;
        _anchorMidX = next is null ? null : anchorMidX;
        if (next is null)
        {
            _hoverStartedAt = null;
            _popupOpenedAt = null;
        }
        else if (!wasVisible)
        {
            double now = MonotonicNow();
            _hoverStartedAt = now;
            _popupOpenedAt = now + (_quickTips || Finishes != null && HoldingFinish ? 0.0 : 0.750);
        }

        _cachedItem = null;
        _titleImage = null;
        _descriptionImages = [];
        _ratingImages = [];
    }

    public void ShowPlacementError(string? text, CGPoint point = default)
    {
        _placementErrorPoint = point;
        if (string.Equals(PlacementErrorText, text, StringComparison.Ordinal))
        {
            return;
        }

        PlacementErrorText = text;
        _placementErrorImage = null;
        if (text is not null)
        {
            _placementErrorImage = OriginalGameplayOverlay.CreateImage(_device, PlacementTooltip.RasterizeHiDpi(text, _placementFont));
        }
    }

    internal static CGRect PreviewBounds(CGRect panel, double? footerLeft)
    {
        double height = footerLeft < panel.X + TextLeft ? panel.Height - FinishHeight : panel.Height;
        return new(panel.X + (TextLeft - 160) / 2, panel.Y + (height - 119) / 2, 160, 119);
    }

    public IReadOnlyList<OriginalGameplayOverlay.Part> Parts(CGSize canvas, int? budget = null)
    {
        if (_placementErrorImage is { } errorImage)
        {
            return [new OriginalGameplayOverlay.Part(errorImage, PlacementTooltip.Rect(errorImage.Size, _placementErrorPoint, canvas))];
        }

        if (_item is not { } item || !DelayElapsed)
        {
            return [];
        }

        const double width = 559.0;
        int wrapWidth = (int)(width - 12.0 - TextLeft);
        if (_cachedItem != item)
        {
            (byte R, byte G, byte B) labelColor = (195, 205, 205);
            string header = item.Price < 1 ? item.Name : $"{item.Name} -- ${item.Price}";
            _titleImage = OriginalGameplayOverlay.Text(header, _titleFont, _device, labelColor);

            string normalizedDesc = item.Description
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal);

            if (normalizedDesc.Length == 0)
            {
                _descriptionImages = [];
            }
            else
            {
                var descLines = new List<OriginalGameplayOverlay.Image>();
                foreach (string paragraph in normalizedDesc.Split('\n', StringSplitOptions.None))
                {
                    foreach (string line in _bodyFont.WrappedLines(paragraph, wrapWidth))
                    {
                        descLines.Add(OriginalGameplayOverlay.Text(line, _bodyFont, _device, labelColor));
                    }
                }
                _descriptionImages = descLines.ToArray();
            }

            (byte R, byte G, byte B) ratingColor = (0, 202, 57);
            var ratingLines = new List<OriginalGameplayOverlay.Image>();
            foreach (string rating in item.Ratings)
            {
                foreach (string line in _bodyFont.WrappedLines(rating, wrapWidth))
                {
                    ratingLines.Add(OriginalGameplayOverlay.Text(line, _bodyFont, _device, ratingColor));
                }
            }
            if (item.Pack is { } pack)
            {
                foreach (string line in _bodyFont.WrappedLines(pack, wrapWidth))
                    ratingLines.Add(OriginalGameplayOverlay.Text(line, _bodyFont, _device, (255, 255, 255)));
            }
            _ratingImages = ratingLines.ToArray();
            _cachedItem = item;
        }

        int bodyLineCount = _descriptionImages.Length + _ratingImages.Length;
        int contentHeight = 12 + _titleFont.LineHeight + bodyLineCount * _bodyFont.LineHeight + 12;
        double bodyHeight = Math.Max(127, contentHeight);
        double height = bodyHeight + (Finishes == null ? 0 : FinishHeight);
        double panelBottom = canvas.Height - 100.0;
        double elapsed = InterfaceEffects
            ? (_popupOpenedAt is { } opened ? Math.Max(0.0, MonotonicNow() - opened) : 0.25)
            : 0.25;
        double progress = Math.Min(1.0, Math.Max(0.0, elapsed / 0.25));
        double visibleHeight = Math.Round(height * progress, MidpointRounding.AwayFromZero);
        if (visibleHeight <= 0.0)
        {
            return [];
        }

        double x = OriginalUIScalingLayout.CatalogPopupOriginX(canvas.Width, popupWidth: width, anchorMidX: _anchorMidX);
        double y = panelBottom - visibleHeight;
        var result = new List<OriginalGameplayOverlay.Part>();

        var panel = new CGRect(x, y, width, height);
        ClassicUi.DrawPopupFrame(_popupTiles, panel, result.Add, panelBottom);

        double? footerLeft = null;
        if (Finishes != null && _anchorMidX is double anchor)
        {
            footerLeft = FinishRow(canvas, anchor, Finishes.Options.Count).X;
            int first = result.Count;
            DrawFinishes(result, canvas, x);
            for (int i = first; i < result.Count; i++)
                footerLeft = Math.Min(footerLeft.Value, result[i].Rect.MinX);
        }
        var box = PreviewBounds(panel, footerLeft);
        var shown = Finishes?.Preview(HoveredFinish ?? SelectedFinish) ?? _thumbnail;
        if (shown is { } thumbnail && thumbnail.Rect.Width > 0.0 && thumbnail.Rect.Height > 0.0)
        {
            double scale = Math.Min(1.0, Math.Min(box.Width / thumbnail.Rect.Width, box.Height / thumbnail.Rect.Height));
            var size = new CGSize(
                Math.Round(thumbnail.Rect.Width * scale, MidpointRounding.AwayFromZero),
                Math.Round(thumbnail.Rect.Height * scale, MidpointRounding.AwayFromZero));
            double thumbX = box.MidX - size.Width / 2;
            double thumbY = item.IsFloorPreview ? box.Y + 34 : box.MidY - size.Height / 2;
            if (thumbY < panelBottom && size.Height > 0.0)
            {
                double clippedH = Math.Min(size.Height, panelBottom - thumbY);
                float uvH = thumbnail.UV.W * (float)(clippedH / size.Height);
                result.Add(new OriginalGameplayOverlay.Part(
                    thumbnail.Image,
                    new CGRect(thumbX, thumbY, size.Width, clippedH),
                    new Vector4(thumbnail.UV.X, thumbnail.UV.Y, thumbnail.UV.Z, uvH)));
            }
        }

        if (budget is { } availableBudget && item.Price > availableBudget)
        {
            ReadOnlySpan<CGRect> redRects =
            [
                new CGRect(box.X, box.Y, box.Width, 1),
                new CGRect(box.X, box.MaxY - 1, box.Width, 1),
                new CGRect(box.X, box.Y, 1, box.Height),
                new CGRect(box.MaxX - 1, box.Y, 1, box.Height),
            ];
            foreach (var r in redRects)
            {
                if (r.MinY >= panelBottom)
                {
                    continue;
                }
                double clippedH = Math.Min(r.MaxY, panelBottom) - r.MinY;
                result.Add(new OriginalGameplayOverlay.Part(_redPixel, new CGRect(r.MinX, r.MinY, r.Width, clippedH)));
            }
        }

        double titleY = y + 12.0;
        if (_titleImage is { } titleImage && titleY + titleImage.Size.Height <= panelBottom)
        {
            result.Add(new OriginalGameplayOverlay.Part(
                titleImage,
                new CGRect(x + TextLeft, titleY, titleImage.Size.Width, titleImage.Size.Height)));
        }

        double lineY = titleY + _titleFont.LineHeight;
        foreach (var line in _descriptionImages)
        {
            if (line.Size.Width > 0.0 && lineY + line.Size.Height <= panelBottom)
            {
                result.Add(new OriginalGameplayOverlay.Part(
                    line,
                    new CGRect(x + TextLeft, lineY, line.Size.Width, line.Size.Height)));
            }
            lineY += _bodyFont.LineHeight;
        }
        foreach (var line in _ratingImages)
        {
            if (line.Size.Width > 0.0 && lineY + line.Size.Height <= panelBottom)
            {
                result.Add(new OriginalGameplayOverlay.Part(
                    line,
                    new CGRect(x + TextLeft, lineY, line.Size.Width, line.Size.Height)));
            }
            lineY += _bodyFont.LineHeight;
        }

        return result;
    }

    private static bool SameThumbnail(OriginalGameplayOverlay.Part? lhs, OriginalGameplayOverlay.Part? rhs) =>
        (lhs, rhs) switch
        {
            (null, null) => true,
            ({ } l, { } r) => ReferenceEquals(l.Image.Texture, r.Image.Texture)
                && l.Image.Size == r.Image.Size
                && l.Rect == r.Rect
                && l.UV == r.UV
                && l.Opacity == r.Opacity,
            _ => false,
        };

    private static double MonotonicNow() =>
        Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}
